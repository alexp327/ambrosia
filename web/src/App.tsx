import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { BrowserRouter, Navigate, Route, Routes } from "react-router";
import { Toaster } from "@/components/ui/sonner";
import { Column } from "./chrome/Column";
import { Footer } from "./chrome/Footer";
import { Header } from "./chrome/Header";
import { ScrollToTop } from "./chrome/ScrollToTop";
import { Sections } from "./chrome/Sections";
import { Session } from "./chrome/Session";
import { Backlog } from "./features/backlog/Backlog";
import { BacklogEntryDetail } from "./features/backlog/BacklogEntryDetail";
import { Search } from "./features/projects/Search";
import { ReviewDetail } from "./features/reviews/ReviewDetail";
import { ReviewList } from "./features/reviews/ReviewList";
import { Stats } from "./features/stats/Stats";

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
 * The list, one Review, Search, the Backlog, one Backlog entry and the stats,
 * and nothing else. nginx serves index.html for unknown paths, so a deep link works.
 */
export function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <Session>
        <BrowserRouter>
          <ScrollToTop />
          {/* Room for the navigation, at the bottom of a phone and the side of
              a desktop, and for the save bar a form puts over both, so neither
              covers the end of a page. */}
          <div className="group/app relative isolate min-h-svh pb-[calc(var(--spacing-bar)+2.5rem)] md:pb-16 md:pl-sidebar md:has-data-[slot=save-bar]:pb-28">
            <Header />
            <Sections />
            <main>
              <Column className="pt-[max(1rem,env(safe-area-inset-top))] md:pt-8">
                <Routes>
                  <Route path="/" element={<ReviewList />} />
                  <Route path="/search" element={<Search />} />
                  {/* Search's old address, so a bookmark of it isn't read as a Review id. */}
                  <Route path="/reviews/new" element={<Navigate to="/search" replace />} />
                  <Route path="/reviews/:id" element={<ReviewDetail />} />
                  <Route path="/backlog" element={<Backlog />} />
                  <Route path="/backlog/:projectId" element={<BacklogEntryDetail />} />
                  <Route path="/stats" element={<Stats />} />
                </Routes>
              </Column>
            </main>
            <Footer />
          </div>
          <Toaster position="top-center" />
        </BrowserRouter>
      </Session>
    </QueryClientProvider>
  );
}
