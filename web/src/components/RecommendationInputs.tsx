import { useId } from "react";
import { Label } from "@/components/ui/label";
import { DatePicker } from "./DatePicker";
import { RecommenderInput } from "./RecommenderInput";

/**
 * Who said to listen, and when, side by side wherever a Project is first
 * recorded — Add to Backlog and the Review form — so the pairing is laid out
 * once. The day is blank unless picked: the app never records a day it wasn't
 * given, and none after today can be picked. Empty means none, for either.
 */
export function RecommendationInputs({
  recommender,
  dateRecommended,
  onRecommenderChange,
  onDateRecommendedChange,
}: {
  recommender: string;
  dateRecommended: string;
  onRecommenderChange: (recommender: string) => void;
  onDateRecommendedChange: (dateRecommended: string) => void;
}) {
  const id = useId();

  return (
    <div className="flex flex-wrap items-end gap-4">
      <div className="min-w-48 flex-1">
        <RecommenderInput value={recommender} onChange={onRecommenderChange} />
      </div>
      <div className="flex flex-col gap-1.5">
        <Label id={`${id}-label`} htmlFor={id} className="text-muted-foreground">
          Date recommended
        </Label>
        <DatePicker id={id} label="Date recommended" value={dateRecommended} onChange={onDateRecommendedChange} optional />
      </div>
    </div>
  );
}
