import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { BrowserRouter, Navigate, Route, Routes } from "react-router";
import { Toaster } from "@/components/ui/sonner";
import { BottomBar } from "./chrome/BottomBar";
import { Footer } from "./chrome/Footer";
import { Header } from "./chrome/Header";
import { Session } from "./chrome/Session";
import { Backlog } from "./features/backlog/Backlog";
import { BacklogEntryDetail } from "./features/backlog/BacklogEntryDetail";
import { Search } from "./features/projects/Search";
import { ReviewDetail } from "./features/reviews/ReviewDetail";
import { ReviewList } from "./features/reviews/ReviewList";

/**
 * One client for the app. Reads are cheap and the data is one User's, so a
 * short staleness window is enough to stop a back-navigation refetching. It
 * outlives a sign-in, which is why {@link Session} clears it when the User
 * changes.
 */
const queryClient = new QueryClient({
  defaultOptions: { queries: { staleTime: 30_000, retry: 1 } },
});

/**
 * The list, one Review, Search, the Backlog and one Backlog entry, and nothing
 * else. nginx serves index.html for unknown paths, so a deep link works.
 */
export function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <Session>
        <BrowserRouter>
          {/* Room at the bottom for the floating bar, so it never covers the
              end of the page. */}
          <div className="pb-32">
            <Header />
            <main className="mx-auto max-w-2xl p-4">
              <Routes>
                <Route path="/" element={<ReviewList />} />
                <Route path="/search" element={<Search />} />
                {/* Search's old address, so a bookmark of it isn't read as a Review id. */}
                <Route path="/reviews/new" element={<Navigate to="/search" replace />} />
                <Route path="/reviews/:id" element={<ReviewDetail />} />
                <Route path="/backlog" element={<Backlog />} />
                <Route path="/backlog/:projectId" element={<BacklogEntryDetail />} />
              </Routes>
            </main>
            <Footer />
          </div>
          <BottomBar />
          <Toaster position="top-center" />
        </BrowserRouter>
      </Session>
    </QueryClientProvider>
  );
}
