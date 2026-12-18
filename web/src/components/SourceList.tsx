import { useState } from "react";
import type { DoneEvent, Source, SourcesEvent } from "../api";
import { PdfLink } from "./PdfLink";

interface Props {
  found: SourcesEvent;
  cited: Set<number>;
  timing?: DoneEvent;
}

/** Раскрывающийся список найденных фрагментов с рангами и временем ответа. */
export function SourceList({ found, cited, timing }: Props) {
  const [open, setOpen] = useState(false);
  return (
    <div className="sources">
      <button className="link" onClick={() => setOpen(!open)}>
        {open ? "▾" : "▸"} Найденные фрагменты ({found.sources.length}) · {found.mode} · {found.variant}
        {timing && (
          <span className="timing">
            {" "}
            · поиск {timing.retrievalMs} мс · первый токен {timing.firstTokenMs ?? "—"} мс · всего{" "}
            {(timing.totalMs / 1000).toFixed(1)} с
          </span>
        )}
      </button>
      {open && found.sources.map((s) => <SourceItem key={s.chunkId} source={s} cited={cited.has(s.n)} />)}
    </div>
  );
}

function SourceItem({ source: s, cited }: { source: Source; cited: boolean }) {
  return (
    <details className={cited ? "src cited-src" : "src"}>
      <summary>
        <b>[{s.n}]</b>{" "}
        <PdfLink source={s}>
          {s.fileName}, стр. {s.page}
        </PdfLink>{" "}
        <span className="muted">
          rrf {s.score.toFixed(4)} · vec #{s.vectorRank ?? "—"} · bm25 #{s.ftsRank ?? "—"}
        </span>
        <div className="src-header">{s.header || s.title}</div>
      </summary>
      <pre>{s.content}</pre>
    </details>
  );
}
