import { ChevronLeftIcon } from "lucide-react";
import { useLocation, useNavigate } from "react-router";
import { Button } from "@/components/ui/button";

/**
 * Back to where the reader came from, with its filters, page and scroll as
 * they left them, or to `home` when this page is the first they opened.
 */
export function BackButton({ home }: { home: string }) {
  const navigate = useNavigate();
  const { key } = useLocation();

  return (
    <Button
      type="button"
      variant="chip"
      size="icon"
      aria-label="Back"
      onClick={() => void (key === "default" ? navigate(home) : navigate(-1))}
    >
      <ChevronLeftIcon aria-hidden="true" />
    </Button>
  );
}
