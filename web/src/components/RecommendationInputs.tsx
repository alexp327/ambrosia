import { useId } from "react";
import { Label } from "@/components/ui/label";
import { DatePicker } from "./DatePicker";

/**
 * The day the Recommender suggested it, beside the Recommender wherever that
 * is asked. Blank unless picked: the app never records a day it wasn't given,
 * and none after today can be picked. Empty means none.
 */
export function DateRecommendedInput({ value, onChange }: { value: string; onChange: (value: string) => void }) {
  const id = useId();

  return (
    <div className="flex flex-col gap-1.5">
      <Label id={`${id}-label`} htmlFor={id} className="text-muted-foreground">
        Date recommended
      </Label>
      <DatePicker id={id} label="Date recommended" value={value} onChange={onChange} optional />
    </div>
  );
}
