import { useEffect, useRef, useState } from "react";
import { SearchIcon, XIcon } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";

/** Long enough to sit out a word being typed, short enough to feel live. */
const debounceMs = 300;

/**
 * Search behind an icon, so it takes no room until it's wanted. Tapping the
 * icon opens a field; the field closes again when it is left empty, and stays
 * open while the URL has a search in it.
 *
 * What is typed reaches the URL, and so the API, only once typing pauses: a
 * request per keystroke would refetch the list for every letter. The URL is
 * still the store; the field's own text is just what hasn't been sent yet.
 */
export function SearchToggle({ search, onChange }: { search: string; onChange: (search: string) => void }) {
  const [text, setText] = useState(search);
  const [open, setOpen] = useState(search !== "");
  // Focused only when tapped open: a search reopened from the URL mustn't
  // raise a phone's keyboard on its own.
  const [tapped, setTapped] = useState(false);
  const field = useRef<HTMLInputElement>(null);

  // The URL can change under the field — back, or a bookmark — and the field
  // follows it, unless the change is the one it just sent.
  const [sent, setSent] = useState<string | null>(null);
  const [seen, setSeen] = useState(search);
  if (search !== seen) {
    setSeen(search);
    setSent(null);
    if (search !== sent) {
      setText(search);
      setOpen(search !== "");
    }
  }

  // Kept current without restarting the wait each time the list re-renders.
  const latest = useRef(onChange);
  useEffect(() => {
    latest.current = onChange;
  });

  useEffect(() => {
    const typed = text.trim();
    if (typed === search) return;
    const wait = setTimeout(() => {
      setSent(typed);
      latest.current(typed);
    }, debounceMs);
    return () => clearTimeout(wait);
  }, [text, search]);

  const close = () => {
    setOpen(false);
    setTapped(false);
  };

  if (!open) {
    return (
      <Button
        type="button"
        variant="outline"
        size="sm"
        className="shrink-0 rounded-full"
        aria-label="Search"
        onClick={() => {
          setTapped(true);
          setOpen(true);
        }}
      >
        <SearchIcon aria-hidden="true" />
      </Button>
    );
  }

  return (
    <div className="relative min-w-0 flex-1">
      <Input
        ref={field}
        type="search"
        // Room for the cross, which stands in for the browser's own so it
        // looks and taps the same everywhere.
        className="pr-11 [&::-webkit-search-cancel-button]:appearance-none"
        autoFocus={tapped}
        value={text}
        onChange={(event) => setText(event.target.value)}
        onBlur={() => text.trim() === "" && close()}
        onKeyDown={(event) => {
          if (event.key !== "Escape") return;
          setText("");
          close();
        }}
        placeholder="Search by artist or title"
        aria-label="Search by artist or title"
      />
      {text !== "" && (
        <Button
          type="button"
          variant="ghost"
          size="icon"
          className="absolute inset-y-0 right-0"
          aria-label="Clear search"
          // Back into the field, ready for the next search; leaving it empty
          // then folds it away as usual.
          onClick={() => {
            setText("");
            field.current?.focus();
          }}
        >
          <XIcon aria-hidden="true" />
        </Button>
      )}
    </div>
  );
}
