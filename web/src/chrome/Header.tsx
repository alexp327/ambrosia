import { UserButton } from "@clerk/react";

/**
 * The marquee and the account menu, and nothing else: no back link, because
 * navigation lives in the bar. Not sticky, so on a phone the screen height
 * goes to the page. The account menu is Clerk's: who is signed in, and the way
 * out.
 */
export function Header() {
  return (
    <header className="mx-auto flex max-w-2xl items-center justify-between px-4 pt-4">
      <p className="m-0 font-script text-5xl text-primary [text-shadow:0_0_16px_--alpha(var(--color-primary)/50%)]">
        Ambrosia
      </p>
      <UserButton />
    </header>
  );
}
