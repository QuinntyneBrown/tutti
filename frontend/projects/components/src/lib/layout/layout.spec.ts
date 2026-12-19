// Traces to: L2-055 AC1–AC3 (panels stack, then 5:7 with Activity under Jobs)
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FactoryLayout } from './layout';

@Component({
  imports: [FactoryLayout],
  templateUrl: './layout.spec.host.html',
})
class Host {}

describe('FactoryLayout', () => {
  it('is the .factory-layout block on the host element (main) with the primary panel first', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const layout = fixture.nativeElement.querySelector('main') as HTMLElement;
    expect(layout.classList).toContain('factory-layout');
    expect(layout.children[0].id).toBe('computers');
  });

  it('puts the other panels in order inside .factory-layout__side', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const side = fixture.nativeElement.querySelector('.factory-layout__side') as HTMLElement;
    expect(Array.from(side.children).map((el) => el.id)).toEqual(['jobs', 'activity']);
  });
});
