import type { ReactNode } from "react";
import { Column } from "./Column";

/**
 * A form's Cancel and Save, docked to the bottom of the screen so they are in
 * reach however long the notes run. On a phone it takes the navigation's
 * place, which hides while one of these is on the page (see `Sections`), so
 * nothing covers it and it covers nothing: App leaves it the room.
 */
export function SaveBar({ children }: { children: ReactNode }) {
  return (
    <div
      data-slot="save-bar"
      className="fixed inset-x-0 bottom-0 z-30 border-t bg-background pt-3 pb-[calc(0.75rem+env(safe-area-inset-bottom))] md:left-sidebar"
    >
      <Column className="flex gap-2.5">{children}</Column>
    </div>
  );
}
