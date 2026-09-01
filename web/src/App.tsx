import { useEffect, useState } from "react";

type Placeholder = {
  id: string;
  label: string;
  createdAt: string;
};

/**
 * A placeholder page. There is no review functionality here yet and no
 * authentication code: access control is Caddy's basic auth alone. The
 * placeholder list exists so a deploy proves the whole path — SPA to API to
 * Postgres — rather than only that static assets are served.
 */
export function App() {
  const [placeholders, setPlaceholders] = useState<Placeholder[] | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    fetch("/api/placeholders")
      .then((response) => {
        if (!response.ok) throw new Error(`API responded ${response.status}`);
        return response.json() as Promise<Placeholder[]>;
      })
      .then(setPlaceholders)
      .catch((cause: unknown) => setError(String(cause)));
  }, []);

  return (
    <main>
      <h1>Ambrosia</h1>
      <p>Plumbing only. No reviews here yet.</p>
      <section>
        <h2>Placeholders from the API</h2>
        {error !== null && <p role="alert">Could not reach the API: {error}</p>}
        {error === null && placeholders === null && <p>Loading…</p>}
        {placeholders !== null && placeholders.length === 0 && <p>None.</p>}
        {placeholders !== null && placeholders.length > 0 && (
          <ul>
            {placeholders.map((placeholder) => (
              <li key={placeholder.id}>{placeholder.label}</li>
            ))}
          </ul>
        )}
      </section>
    </main>
  );
}
