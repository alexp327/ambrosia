import { BrowserRouter, Route, Routes } from "react-router";
import { NewReview } from "./reviews/NewReview";
import { ReviewDetail } from "./reviews/ReviewDetail";
import { ReviewList } from "./reviews/ReviewList";

/**
 * Three routes and nothing else: the list, one Review, and the new-review
 * flow. nginx serves index.html for unknown paths, so a deep link works.
 */
export function App() {
  return (
    <BrowserRouter>
      <main>
        <Routes>
          <Route path="/" element={<ReviewList />} />
          <Route path="/reviews/new" element={<NewReview />} />
          <Route path="/reviews/:id" element={<ReviewDetail />} />
        </Routes>
      </main>
    </BrowserRouter>
  );
}
