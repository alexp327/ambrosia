import { UserButton } from "@clerk/react";
import { Column } from "./Column";

/**
 * The app's name and the account menu. On a desktop the name heads the
 * sidebar; on a phone the page's own title is enough, so there it is only read
 * out. The menu, Clerk's, is who is signed in and the way out. It sits at the
 * end of that title's line on both, and takes no height of its own; its tap
 * area runs past the picture, into the margin.
 */
export function Header() {
  return (
    <header>
      <Wordmark className="max-md:sr-only md:fixed md:top-0 md:left-0 md:z-40 md:pt-6 md:pl-[calc(1.5rem+env(safe-area-inset-left))]" />
      <Column className="relative">
        <div className="absolute top-[max(1rem,env(safe-area-inset-top))] right-[max(1rem,env(safe-area-inset-right))] z-10 -mr-1.5 grid size-11 place-items-center md:top-8 md:right-10">
          <UserButton />
        </div>
      </Column>
    </header>
  );
}

export function Wordmark({ className }: { className?: string }) {
  return (
    <p className={className}>
      <span className="flex items-center gap-2.5 text-[1.1875rem] font-strong tracking-tight">
        <span aria-hidden="true" className="size-5.5 rounded-full border-7 border-primary" />
        Ambrosia
      </span>
    </p>
  );
}
