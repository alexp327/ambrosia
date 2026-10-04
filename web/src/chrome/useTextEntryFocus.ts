import { useEffect, useState } from "react";

/** Controls that raise a phone's keyboard. A checkbox or a button does not. */
const notTextEntry = new Set([
  "button",
  "checkbox",
  "color",
  "file",
  "hidden",
  "image",
  "radio",
  "range",
  "reset",
  "submit",
]);

function isTextEntry(target: EventTarget | null): boolean {
  if (target instanceof HTMLTextAreaElement) return true;
  if (target instanceof HTMLInputElement) return !notTextEntry.has(target.type);
  return target instanceof HTMLElement && target.isContentEditable;
}

/**
 * Whether the reader is typing somewhere on the page. Listened for on the
 * document rather than wired into each field, so a field added later is
 * covered without anyone remembering to.
 */
export function useTextEntryFocus(): boolean {
  const [typing, setTyping] = useState(() => isTextEntry(document.activeElement));

  useEffect(() => {
    // focusout fires before focus lands on the next element, so moving from
    // one field to another reads the field it moved to, not the gap between.
    const onFocusIn = (event: FocusEvent) => setTyping(isTextEntry(event.target));
    const onFocusOut = (event: FocusEvent) => setTyping(isTextEntry(event.relatedTarget));
    document.addEventListener("focusin", onFocusIn);
    document.addEventListener("focusout", onFocusOut);
    return () => {
      document.removeEventListener("focusin", onFocusIn);
      document.removeEventListener("focusout", onFocusOut);
    };
  }, []);

  return typing;
}
