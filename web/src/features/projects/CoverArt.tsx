/**
 * Not every Project has art, and a URL that is present can still fail to load
 * — a search result's is a guess that may lead nowhere. Both cases fall back
 * to a tile of the same size, which keeps rows and headers aligned.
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
      className={className}
      src={url}
      alt={`Cover art for ${title}`}
      loading="lazy"
      onError={(event) => {
        event.currentTarget.classList.add("cover-art-missing");
        event.currentTarget.removeAttribute("src");
      }}
    />
  );
}
