import { Injectable, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';

/** The mesh part of GET /api/health (L2-054, L2-010): how this computer is on the network. */
export interface MeshHealth {
  status: string;
  /** `connected`, `isolated`, `interface-not-found` or `starting`. */
  mode: string;
  onlinePeers: number;
  /** The multicast group and port, as "239.255.77.77:47700" (L2-036 AC8). */
  group?: string;
  /** The current Wi-Fi network name as reported by the OS, or null when unavailable (L2-036 AC9, L2-035 AC5). */
  wifi?: string | null;
}

/**
 * How this computer is on the network, from GET /api/health, read when the factory page opens.
 * `isolated`: no usable network interface, so it works on its own (the MP "isolated" state).
 */
@Injectable({ providedIn: 'root' })
export class MeshStore {
  private readonly http = inject(HttpClient);
  readonly mesh = signal<MeshHealth | null>(null);
  readonly isolated = computed(() => {
    const mode = this.mesh()?.mode;
    return mode === 'isolated' || mode === 'interface-not-found';
  });

  load(): void {
    // The health endpoint answers 503 with the same body when storage is unhealthy.
    const keep = (body: { mesh?: MeshHealth } | null) => this.mesh.set(body?.mesh ?? null);
    this.http.get<{ mesh?: MeshHealth }>('/api/health').subscribe({
      next: keep,
      error: (e) => keep(e?.error ?? null),
    });
  }
}
