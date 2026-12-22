export interface ImageryFrame {
  readonly id: string;
  readonly timestamp: number;
  readonly url: string;
  readonly thumbnailUrl?: string;
  readonly alt: string;
  readonly headingDeg?: number;
  readonly sunAngleDeg?: number;
}

export interface ImageryAnnotation {
  readonly id: string;
  readonly frameId: string;
  readonly label: string;
  readonly tag?: string;
  /** Percentage coordinates (0–100) relative to the image surface. */
  readonly x: number;
  readonly y: number;
  readonly width: number;
  readonly height: number;
}

export interface ImageryRegionDraft {
  readonly frameId: string;
  readonly x: number;
  readonly y: number;
  readonly width: number;
  readonly height: number;
}

export function sortImageryFrames(frames: readonly ImageryFrame[]): readonly ImageryFrame[] {
  return [...frames].sort((a, b) => a.timestamp - b.timestamp || a.id.localeCompare(b.id));
}

export function formatCardinal(deg: number): string {
  const normalized = ((deg % 360) + 360) % 360;
  const dirs = ['N', 'NE', 'E', 'SE', 'S', 'SW', 'W', 'NW'];
  return dirs[Math.round(normalized / 45) % 8];
}
