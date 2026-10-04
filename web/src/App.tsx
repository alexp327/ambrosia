import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { BrowserRouter, Route, Routes } from "react-router";
import { Toaster } from "@/components/ui/sonner";
import { BottomBar } from "./chrome/BottomBar";
import { Footer } from "./chrome/Footer";
import { Header } from "./chrome/Header";
import { NewReview } from "./features/reviews/NewReview";
import { ReduxQueue } from "./features/reviews/ReduxQueue";
import { ReviewDetail } from "./features/reviews/ReviewDetail";
import { ReviewList } from "./features/reviews/ReviewList";

/**
 * One client for the app. Reads are cheap and the data is one person's, so a
 * short staleness window is enough to stop a back-navigation refetching.
 */
const queryClient = new QueryClient({
  defaultOptions: { queries: { staleTime: 30_000, retry: 1 } },
});

/**
 * Four routes and nothing else: the list, one Review, the new-review flow
 * and the Redux Queue. nginx serves index.html for unknown paths, so a deep link works.
 */
export function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <BrowserRouter>
        {/* Room at the bottom for the floating bar, so it never covers the
            end of the page. */}
        <div className="pb-32">
          <Header />
          <main className="mx-auto max-w-2xl p-4">
            <Routes>
              <Route path="/" element={<ReviewList />} />
              <Route path="/reviews/new" element={<NewReview />} />
              <Route path="/reviews/:id" element={<ReviewDetail />} />
              <Route path="/redux" element={<ReduxQueue />} />
            </Routes>
          </main>
          <Footer />
        </div>
        <BottomBar />
        <Toaster position="top-center" />
      </BrowserRouter>
    </QueryClientProvider>
  );
}
