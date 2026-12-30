import { localExplanation } from '../jobs/prompt-reader/local-explanation';

describe('L2-349 offline job descriptions', () => {
  it('always supplies 50 words, including at sentence boundaries', () => {
    for (let length = 1; length <= 100; length++) {
      const prompt = "@github-checkpoints\n@task\nCheck " + Array.from({ length: length - 1 }, (_, i) => "invoice" + i + ".").join(" ");
      const text = localExplanation(prompt);
      expect(text.split(/\s+/).length, prompt).toBe(50);
      expect(text).toContain('Check');
      expect(text).not.toContain('@github-checkpoints');
    }
  });

  it('keeps the actual assignment when surrounded by long shared guidance', () => {
    const text = localExplanation('Follow repository policies. '.repeat(50) +
      '\n@task\nVerify the CSV export.\n' + 'Read the instructions first. '.repeat(50));
    expect(text).toContain('Verify the CSV export');
  });
});
