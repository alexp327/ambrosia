import { useId } from "react";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";

/**
 * Free text, with nothing offered: a name is typed as it comes to mind. The
 * Review form, the Backlog modal and a Backlog entry's page all use it.
 */
export function RecommenderInput({ value, onChange }: { value: string; onChange: (value: string) => void }) {
  const id = useId();

  return (
    <div className="flex flex-col gap-1.5">
      <Label htmlFor={id} className="text-muted-foreground">
        Recommended by
      </Label>
      <Input id={id} type="text" value={value} maxLength={200} onChange={(event) => onChange(event.target.value)} />
    </div>
  );
}
