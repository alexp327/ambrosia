/**
 * Not every Project has art, and a URL that is present can still fail to load
 * — a search result's is a guess that may lead nowhere. Both cases fall back
 * to a tile of the same size, which keeps rows and headers aligned.
 *
 * Art arrives slowly: the archive answers with two uncacheable redirects
 * before the image, a second or more per cover. Until it lands the tile pulses,
 * so a wait reads as loading rather than missing, and the image fades in.
 */
export function CoverArt({
  url,
  title,
  large = false,
}: {
  url: string | null;
  title: string;
  large?: boolean;
}) {
  const className = large ? "cover-art cover-art-large" : "cover-art";

  if (url === null) return <div className={`${className} cover-art-missing`} aria-hidden="true" />;

  return (
    <img
      // A new URL is a new image: remount so it starts loading again rather
      // than inheriting the last one's loaded or missing state.
      key={url}
      className={`${className} cover-art-loading`}
      src={url}
      alt={`Cover art for ${title}`}
      // A header's art is the one thing on its page, so it goes first rather
      // than waiting its turn; a list's rows can wait until they are near.
      loading={large ? "eager" : "lazy"}
      fetchPriority={large ? "high" : "auto"}
      onLoad={(event) => {
        event.currentTarget.classList.replace("cover-art-loading", "cover-art-loaded");
      }}
      onError={(event) => {
        event.currentTarget.classList.replace("cover-art-loading", "cover-art-missing");
        event.currentTarget.removeAttribute("src");
      }}
    />
  );
}
