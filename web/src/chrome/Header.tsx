/**
 * The marquee, and nothing else: no back link, because navigation lives in the
 * bar. Not sticky, so on a phone the screen height goes to the page.
 */
export function Header() {
  return (
    <header className="mx-auto max-w-2xl px-4 pt-4">
      <p className="m-0 font-script text-5xl text-primary [text-shadow:0_0_16px_--alpha(var(--color-primary)/50%)]">
        Ambrosia
      </p>
    </header>
  );
}
