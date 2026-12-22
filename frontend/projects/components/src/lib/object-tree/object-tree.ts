import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  ElementRef,
  input,
  model,
  output,
  signal,
  untracked,
  viewChildren,
} from '@angular/core';
import { Selectable, type TreeActions, type TreeSelection } from './selectable';

export interface TreeNode {
  readonly id: string;
  readonly label: string;
  readonly branch?: boolean;
}
type Path = readonly string[];
interface Branch {
  children: readonly TreeNode[];
  status: string;
}
interface Row {
  node: TreeNode;
  path: Path;
  key: string;
  branch?: Branch;
  position: number;
  count: number;
}

@Component({
  selector: 'tutti-object-tree',
  imports: [Selectable],
  templateUrl: './object-tree.html',
  styleUrl: './object-tree.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ObjectTree {
  readonly roots = input.required<readonly TreeNode[]>();
  readonly resolveChildren = input.required<(path: Path) => Promise<readonly TreeNode[]>>();
  readonly revision = input(0);
  readonly label = input('Objects');
  readonly selectedPath = model<Path>([]);
  readonly activated = output<Path>();
  readonly selectionRequested = output<TreeSelection>();
  readonly actions = output<TreeActions>();

  private readonly branches = signal(new Map<string, Branch>());
  private readonly items = viewChildren<ElementRef<HTMLElement>>('item');
  protected readonly focusKey = signal('');
  protected readonly selectedKey = computed(() => JSON.stringify(this.selectedPath()));
  protected readonly rows = computed(() => {
    const rows: Row[] = [];
    const visit = (nodes: readonly TreeNode[], parent: Path) => {
      nodes.forEach((node, index) => {
        const path = [...parent, node.id];
        const key = JSON.stringify(path);
        const branch = node.branch ? this.branches().get(key) : undefined;
        rows.push({ node, path, key, branch, position: index + 1, count: nodes.length });
        if (branch) visit(branch.children, path);
      });
    };
    visit(this.roots(), []);
    return rows;
  });
  protected readonly tabKey = computed(() => {
    const keys = new Set(this.rows().map((row) => row.key));
    let path: string[] = JSON.parse(this.focusKey() || this.selectedKey());
    while (path.length) {
      const key = JSON.stringify(path);
      if (keys.has(key)) return key;
      path.pop();
    }
    return this.rows()[0]?.key;
  });

  constructor() {
    effect(() => {
      this.revision();
      this.roots();
      this.resolveChildren();
      untracked(() => {
        for (const row of this.rows()) if (row.branch) this.load(row);
      });
    });
    // Remove detached branches and invalidate their outstanding requests.
    effect(() => {
      const visible = new Set(
        this.rows()
          .filter((row) => row.branch)
          .map((row) => row.key),
      );
      if (visible.size !== this.branches().size) {
        this.branches.update((map) => new Map([...map].filter(([key]) => visible.has(key))));
      }
    });
    // Reveal only exact ancestors of a host-supplied selection.
    effect(() => {
      const path = this.selectedPath();
      untracked(() => {
        for (let i = 1; i < path.length; i++) {
          const key = JSON.stringify(path.slice(0, i));
          const row = this.rows().find((r) => r.key === key);
          if (row?.node.branch && !row.branch) {
            this.load(row);
            break;
          }
        }
      });
    });
  }

  private async load(row: Row) {
    const pending: Branch = { children: row.branch?.children ?? [], status: 'Loading…' };
    this.branches.update((map) => new Map(map).set(row.key, pending));
    let next: Branch;
    try {
      const children = await this.resolveChildren()(row.path);
      next = { children, status: children.length ? '' : 'No objects' };
    } catch {
      next = { children: [], status: 'Could not load. Reopen to retry.' };
    }
    if (this.branches().get(row.key) !== pending) return;
    const focused = this.items().findIndex(
      (item) => item.nativeElement === item.nativeElement.ownerDocument.activeElement,
    );
    const previous = this.rows()[focused];
    this.branches.update((map) => new Map(map).set(row.key, next));
    if (previous && !this.rows().some((item) => item.key === previous.key)) {
      this.focus(this.rows().findIndex((item) => item.key === row.key));
    }
    const path = this.selectedPath();
    if (row.path.every((id, i) => path[i] === id) && path.length > row.path.length + 1) {
      const child = this.rows().find(
        (r) => r.key === JSON.stringify(path.slice(0, row.path.length + 1)),
      );
      if (child?.node.branch && !child.branch) this.load(child);
    }
  }

  protected toggle(row: Row) {
    this.focus(this.rows().indexOf(row));
    if (!row.branch) this.load(row);
    else
      this.branches.update((map) => {
        const copy = new Map(map);
        copy.delete(row.key);
        return copy;
      });
  }
  protected activate(path: Path) {
    this.selectedPath.set(path);
    this.activated.emit(path);
  }
  private focus(index: number) {
    this.items()[index]?.nativeElement.focus();
  }
  protected key(event: KeyboardEvent, row: Row, index: number) {
    switch (event.key) {
      case 'Home':
        this.focus(0);
        break;
      case 'End':
        this.focus(this.rows().length - 1);
        break;
      case 'ArrowDown':
        this.focus(index + 1);
        break;
      case 'ArrowUp':
        this.focus(index - 1);
        break;
      case 'ArrowRight':
        if (row.node.branch && !row.branch) this.toggle(row);
        else if (row.branch?.children.length) this.focus(index + 1);
        break;
      case 'ArrowLeft':
        if (row.branch) this.toggle(row);
        else
          this.focus(this.rows().findIndex((r) => r.key === JSON.stringify(row.path.slice(0, -1))));
        break;
      default:
        return;
    }
    event.preventDefault();
  }
}
