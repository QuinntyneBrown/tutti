/** One SVG shape of a 24×24 Lucide icon (ISC licence), drawn with currentColor. */
export type IconShape =
  | { readonly path: string }
  | { readonly circle: readonly [cx: number, cy: number, r: number] }
  | { readonly rect: readonly [x: number, y: number, width: number, height: number, rx: number] };
