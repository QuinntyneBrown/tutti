import { TestBed } from '@angular/core/testing';
import { NetworkRing, RingAlone, RingComputer, RingLink } from './network-ring';

const COMPUTERS: RingComputer[] = [
  { name: "Ada's MacBook Pro", state: 'running', self: true, busy: 1, slots: 2 },
  { name: "Kofi's ThinkPad", state: 'running', busy: 1, slots: 1 },
  { name: "Mira's Mac mini", state: 'idle', busy: 0, slots: 2 },
  { name: "Sami's Windows PC", state: 'paused', busy: 0, slots: 1 },
  { name: "Lena's MacBook Air", state: 'offline', busy: 0, slots: 1, lastSeen: '2 h ago' },
];
const LINKS: RingLink[] = [{ from: "Ada's MacBook Pro", to: "Kofi's ThinkPad" }];

async function render(opts: { alone?: RingAlone; selected?: string | null; computers?: RingComputer[] } = {}) {
  const fixture = TestBed.createComponent(NetworkRing);
  fixture.componentRef.setInput('computers', opts.computers ?? COMPUTERS);
  fixture.componentRef.setInput('links', LINKS);
  fixture.componentRef.setInput('running', 2);
  fixture.componentRef.setInput('factory', 'Studio');
  fixture.componentRef.setInput('multicast', '239.42.0.7:5310');
  fixture.componentRef.setInput('alone', opts.alone ?? 'no');
  fixture.componentRef.setInput('selected', opts.selected ?? null);
  await fixture.whenStable();
  const svg = (fixture.nativeElement as HTMLElement).querySelector('svg')!;
  const nodes = [...svg.querySelectorAll('.network-ring__computer')] as SVGGElement[];
  return { fixture, svg, nodes };
}

function key(el: Element, k: string) {
  el.dispatchEvent(new KeyboardEvent('keydown', { key: k, bubbles: true, cancelable: true }));
}

describe('NetworkRing', () => {
  it('is a group named for the factory with the ring, the running count and one node per computer', async () => {
    const { svg, nodes } = await render();
    expect(svg.classList).toContain('network-ring');
    expect(svg.getAttribute('role')).toBe('group');
    expect(svg.getAttribute('aria-label')).toBe('Computers in Studio');
    expect(svg.getAttribute('viewBox')).toBe('-60 0 560 300');
    expect(svg.querySelector('.network-ring__track')?.classList).not.toContain('network-ring__track--quiet');
    expect(svg.querySelector('.network-ring__count')?.textContent?.trim()).toBe('2');
    expect(svg.querySelector('.network-ring__count-label')?.textContent?.trim()).toBe('jobs running');
    expect(nodes.length).toBe(5);
  });

  it('puts this computer on top with a hollow centre and names each node with its status', async () => {
    const { nodes } = await render();
    const self = nodes[0];
    const node = self.querySelector('.network-ring__node')!;
    expect(node.getAttribute('cx')).toBe('220');
    expect(node.getAttribute('cy')).toBe('50');
    expect(node.classList).toContain('network-ring__node--running');
    expect(self.querySelector('.network-ring__self')).not.toBeNull();
    expect(self.getAttribute('aria-label')).toBe("Ada's MacBook Pro, this computer · running 1 of 2");
    expect(self.querySelector('.network-ring__sub')?.textContent).toBe('this computer · running 1 of 2');
    expect(self.querySelector('.network-ring__sub')?.classList).toContain('network-ring__sub--running');
    expect(nodes[2].getAttribute('aria-label')).toBe("Mira's Mac mini, idle");
    expect(nodes[3].querySelector('.network-ring__node')?.classList).toContain('network-ring__node--paused');
    expect(nodes[3].querySelector('.network-ring__sub')?.classList).toContain('network-ring__sub--paused');
    expect(nodes[4].getAttribute('aria-label')).toBe("Lena's MacBook Air, offline · 2 h ago");
    expect(nodes[4].querySelector('.network-ring__name')?.classList).toContain('network-ring__name--offline');
  });

  it('draws a chord with a travelling dot for each link, hidden from assistive tech', async () => {
    const { svg } = await render();
    const links = svg.querySelectorAll('.network-ring__link');
    expect(links.length).toBe(1);
    const group = links[0].parentElement!;
    expect(group.getAttribute('aria-hidden')).toBe('true');
    expect(group.querySelector('.network-ring__pulse')).not.toBeNull();
  });

  it('online nodes are toggle buttons; Enter and Space select or clear, click selects', async () => {
    const { fixture, nodes } = await render();
    const kofi = nodes[1];
    expect(kofi.getAttribute('role')).toBe('button');
    expect(kofi.getAttribute('tabindex')).toBe('0');
    expect(kofi.getAttribute('aria-pressed')).toBe('false');

    key(kofi, 'Enter');
    await fixture.whenStable();
    expect(fixture.componentInstance.selected()).toBe("Kofi's ThinkPad");
    expect(kofi.getAttribute('aria-pressed')).toBe('true');
    expect(kofi.querySelector('.network-ring__selected')).not.toBeNull();

    key(kofi, ' ');
    await fixture.whenStable();
    expect(fixture.componentInstance.selected()).toBeNull();

    nodes[2].dispatchEvent(new MouseEvent('click', { bubbles: true }));
    await fixture.whenStable();
    expect(fixture.componentInstance.selected()).toBe("Mira's Mac mini");
  });

  it('offline nodes are not focusable and cannot be selected', async () => {
    const { fixture, nodes } = await render();
    const lena = nodes[4];
    expect(lena.classList).toContain('network-ring__computer--offline');
    expect(lena.getAttribute('tabindex')).toBe('-1');
    lena.dispatchEvent(new MouseEvent('click', { bubbles: true }));
    key(lena, 'Enter');
    await fixture.whenStable();
    expect(fixture.componentInstance.selected()).toBeNull();
  });

  it('while looking for peers: a quiet ring, four empty seats, the readout and a beacon on this computer', async () => {
    const { svg } = await render({ alone: 'searching', computers: [COMPUTERS[0]] });
    expect(svg.querySelector('.network-ring__track')?.classList).toContain('network-ring__track--quiet');
    expect(svg.querySelectorAll('.network-ring__seat').length).toBe(4);
    expect(svg.querySelector('.network-ring__readout')?.textContent?.trim()).toBe('No peers found yet');
    expect(svg.querySelector('.network-ring__readout-sub')?.textContent?.trim()).toBe('239.42.0.7:5310');
    expect(svg.querySelector('.network-ring__count')).toBeNull();
    expect(svg.querySelector('.network-ring__beacon')).not.toBeNull();
  });

  it('isolated reads "Working on its own · no network"', async () => {
    const { svg } = await render({ alone: 'isolated', computers: [COMPUTERS[0]] });
    expect(svg.querySelector('.network-ring__readout')?.textContent?.trim()).toBe('Working on its own');
    expect(svg.querySelector('.network-ring__readout-sub')?.textContent?.trim()).toBe('no network');
  });

  it('says "running <n>" when the slot count is not known', async () => {
    const { nodes } = await render({
      computers: [{ name: "Ada's MacBook Pro", state: 'running', self: true, busy: 1, slots: null }],
    });
    expect(nodes[0].getAttribute('aria-label')).toBe("Ada's MacBook Pro, this computer · running 1");
  });
});
