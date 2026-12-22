import { NgComponentOutlet } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  InputSignal,
  Type,
  input,
  linkedSignal,
  output,
  resource,
} from '@angular/core';
import { Button } from '../button/button';
import { ButtonGroup } from '../button-group/button-group';
import { Card } from '../card/card';
import { DescriptionList } from '../description-list/description-list';
import { Dialog } from '../dialog/dialog';
import { Fact } from '../fact/fact';
import { List } from '../list/list';
import { ListItem } from '../list-item/list-item';

export interface BrowseObject {
  readonly id: string;
  readonly label: string;
  readonly type: string;
  readonly folder?: boolean;
}

/** A registered preview receives the selected child through its object input. */
export interface ObjectView {
  readonly object: InputSignal<BrowseObject>;
}

type Path = readonly string[];
type Presentation = 'cards' | 'list';

@Component({
  selector: 'tutti-object-browser',
  imports: [
    Button,
    ButtonGroup,
    Card,
    DescriptionList,
    Dialog,
    Fact,
    List,
    ListItem,
    NgComponentOutlet,
  ],
  templateUrl: './object-browser.html',
  styleUrl: './object-browser.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ObjectBrowser {
  readonly path = input.required<Path>();
  readonly load =
    input.required<(path: Path, signal: AbortSignal) => Promise<readonly BrowseObject[]>>();
  readonly views = input<ReadonlyMap<string, Type<ObjectView>>>(new Map());
  readonly presentation = input<Presentation>('cards');
  readonly presentationChange = output<Presentation>();
  readonly navigate = output<Path>();
  readonly selected = output<BrowseObject>();

  protected readonly options = [
    { value: 'cards', label: 'Cards' },
    { value: 'list', label: 'List' },
  ] as const;

  protected readonly folder = resource({
    params: this.path,
    loader: ({ params, abortSignal }) => this.load()(params, abortSignal),
  });
  protected readonly selection = linkedSignal<Path, string | null>({
    source: this.path,
    computation: () => null,
  });
  protected readonly preview = linkedSignal<Path, BrowseObject | null>({
    source: this.path,
    computation: () => null,
  });

  protected activate(item: BrowseObject): void {
    if (item.folder) {
      this.navigate.emit([...this.path(), item.id]);
      return;
    }
    this.selection.set(item.id);
    this.preview.set(item);
    this.selected.emit(item);
  }
}
