import type { ReactNode } from "react";
import type { Source } from "../api";
import { PdfLink } from "./PdfLink";

// [1], [2, 3], [1; 4] — тот же формат, что в Citations.cs на сервере.
const CITATION = /\[(\d+(?:\s*[,;]\s*\d+)*)\]/g;

/** Текст ответа с кликабельными ссылками [n] → PDF на нужной странице. */
export function AnswerText({ text, sources }: { text: string; sources: Map<number, Source> }) {
  const parts: ReactNode[] = [];
  let last = 0;
  for (const m of text.matchAll(CITATION)) {
    parts.push(text.slice(last, m.index));
    m[1].split(/\s*[,;]\s*/).forEach((num, i) => {
      parts.push(<CitationBadge key={`${m.index}-${i}`} n={Number(num)} source={sources.get(Number(num))} />);
    });
    last = m.index + m[0].length;
  }
  parts.push(text.slice(last));
  return <>{parts}</>;
}

function CitationBadge({ n, source }: { n: number; source?: Source }) {
  if (!source) {
    return (
      <span className="badge bad" title="нет такого фрагмента">
        {n}
      </span>
    );
  }
  const title = `${source.header || source.title}\n${source.fileName}, стр. ${source.page}`;
  return (
    <PdfLink source={source} className="badge" title={title}>
      {n}
    </PdfLink>
  );
}
