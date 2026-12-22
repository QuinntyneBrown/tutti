import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { ObjectTree, type TreeNode } from '../object-tree/object-tree';

export interface DestinationNode {
  readonly id: string;
  readonly label: string;
  readonly disabledReason?: string;
  readonly children?: readonly DestinationNode[];
}

function rows(nodes: readonly DestinationNode[]): TreeNode[] {
  return nodes.map(({ id, label, disabledReason, children }) => ({
    id,
    label: disabledReason ? `${label} (${disabledReason})` : label,
    branch: !!children?.length,
  }));
}

@Component({
  selector: 'tutti-destination-picker',
  imports: [ObjectTree],
  templateUrl: './destination-picker.html',
  styleUrl: './destination-picker.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DestinationPicker {
  readonly label = input('Destination');
  readonly roots = input.required<readonly DestinationNode[]>();
  readonly value = model<readonly string[]>([]);
  protected readonly entries = computed(() => rows(this.roots()));
  protected readonly children = async (path: readonly string[]) =>
    rows(this.find(path)?.children ?? []);

  private find(path: readonly string[]): DestinationNode | undefined {
    let nodes = this.roots();
    let node: DestinationNode | undefined;
    for (const id of path) {
      node = nodes.find((candidate) => candidate.id === id);
      if (!node) return undefined;
      nodes = node.children ?? [];
    }
    return node;
  }

  protected choose(tree: ObjectTree, path: readonly string[]) {
    const node = this.find(path);
    // ObjectTree selects before activation. Reject only the destination, keeping focus and expansion.
    if (!node || node.disabledReason) tree.selectedPath.set(this.value());
    else this.value.set(path);
  }
}
