import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { CodeBlock, StepItem, Steps, Tabs, type Tab } from '@tutti/components';

const DEVICE_TABS: readonly Tab[] = [
  { id: 'android', label: 'Android', controls: 'device-panel' },
  { id: 'ios', label: 'iPhone and iPad', controls: 'device-panel' },
  { id: 'computers', label: 'Computers', controls: 'device-panel' },
];

const CLI_TABS: readonly Tab[] = [
  { id: 'curl', label: 'curl', controls: 'cli-panel' },
  { id: 'node', label: 'Node', controls: 'cli-panel' },
  { id: 'python', label: 'Python', controls: 'cli-panel' },
];

/**
 * Trust the certificate (L2-077, MP TrustGuide): numbered steps for Android, iPhone and iPad, and computers, which
 * download the authority from the gateway's plain-HTTP address; then a command to copy for curl, Node and Python that
 * trusts `tutti-ca.crt` and calls `/api/jobs`. Each group is an ARIA tablist (← / →, Home, End) over one panel.
 */
@Component({
  selector: 'app-trust-guide',
  imports: [Tabs, Steps, StepItem, CodeBlock],
  templateUrl: './trust-guide.html',
  styleUrl: './trust-guide.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'trust' },
})
export class TrustGuide {
  /** The address client programs use, such as https://quinns-mac.local:7443. */
  readonly address = input.required<string>();
  /** Where a device downloads the authority: http://<name>.local/tutti-ca.crt. */
  readonly download = input.required<string>();
  /** The authority's name, as devices show it. */
  readonly authority = input.required<string>();
  /** Whether home network access is on: a device can only download the file while it is. */
  readonly homeNetwork = input(false);

  protected readonly file = 'tutti-ca.crt';
  protected readonly deviceTabs = DEVICE_TABS;
  protected readonly cliTabs = CLI_TABS;
  protected readonly device = signal('android');
  protected readonly cli = signal('curl');

  protected readonly linux = `sudo cp ${this.file} /usr/local/share/ca-certificates/\nsudo update-ca-certificates`;
  protected readonly curl = computed(
    () => `curl --cacert ${this.file} \\\n  -H "Authorization: Bearer $TUTTI_TOKEN" \\\n  ${this.address()}/api/jobs`,
  );
  protected readonly node = computed(
    () =>
      `NODE_EXTRA_CA_CERTS=./${this.file} node -e '\nfetch("${this.address()}/api/jobs", {\n` +
      '  headers: { Authorization: `Bearer ${process.env.TUTTI_TOKEN}` },\n' +
      "}).then((r) => r.json()).then(console.log)'",
  );
  protected readonly python = computed(
    () =>
      `import os, requests\n\nr = requests.get(\n    "${this.address()}/api/jobs",\n` +
      `    headers={"Authorization": f"Bearer {os.environ['TUTTI_TOKEN']}"},\n    verify="${this.file}",\n)\nprint(r.json())`,
  );
}
