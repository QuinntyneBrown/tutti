import { TestBed } from '@angular/core/testing';
import { Components } from '@tutti/components';

// The application consumes the component library by its package name,
// straight from the library's source, with no separate library build.
describe('component library', () => {
  it('is importable from @tutti/components and renders', async () => {
    await TestBed.configureTestingModule({ imports: [Components] }).compileComponents();
    const fixture = TestBed.createComponent(Components);
    await fixture.whenStable();
    expect(fixture.nativeElement.textContent).toContain('components works!');
  });
});
