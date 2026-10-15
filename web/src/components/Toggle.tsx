import { useId } from "react";
import { Label } from "@/components/ui/label";
import { Switch } from "@/components/ui/switch";

/**
 * The label fills the rest of the row, so the target is the full width of a
 * phone. Helper text sits inside it, so tapping that flips the switch too, but
 * the switch is named by the label alone and only described by the helper.
 */
export function Toggle({
  label,
  description,
  checked,
  onCheckedChange,
}: {
  label: string;
  description?: string;
  checked: boolean;
  onCheckedChange: (checked: boolean) => void;
}) {
  const id = useId();
  return (
    <div className="flex min-h-11 items-center gap-3">
      <Switch
        id={id}
        checked={checked}
        onCheckedChange={onCheckedChange}
        aria-labelledby={`${id}-label`}
        aria-describedby={description === undefined ? undefined : `${id}-description`}
      />
      <Label
        htmlFor={id}
        className="min-h-11 flex-1 flex-col items-start justify-center gap-1 text-base font-normal"
      >
        <span id={`${id}-label`}>{label}</span>
        {description !== undefined && (
          <span id={`${id}-description`} className="text-sm text-muted-foreground">
            {description}
          </span>
        )}
      </Label>
    </div>
  );
}
