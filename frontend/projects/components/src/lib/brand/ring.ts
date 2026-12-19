/**
 * Geometry of the Tutti mark, from the Magic Patterns "Tutti Logo" sheet
 * (shared/tutti/brand.tsx): five equal nodes on one shared ring, in a 64×64 box.
 */
export const RING_RADIUS = 20;
export const RING_CENTRE = 32;

export interface RingNode {
  readonly x: number;
  readonly y: number;
}

export const RING_NODES: readonly RingNode[] = Array.from({ length: 5 }, (_, k) => {
  const a = ((-90 + k * 72) * Math.PI) / 180;
  return { x: RING_CENTRE + RING_RADIUS * Math.cos(a), y: RING_CENTRE + RING_RADIUS * Math.sin(a) };
});
