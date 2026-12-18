import type { DoneEvent, SourcesEvent } from "../api";
import { AnswerText } from "./AnswerText";
import { PdfLink } from "./PdfLink";
import { SourceList } from "./SourceList";

/** Один вопрос и всё, что пришло на него в ответ. */
export interface Turn {
  id: number;
  question: string;
  answer: string;
  found?: SourcesEvent;
  done?: DoneEvent;
  error?: string;
  streaming: boolean;
}

export function TurnView({ turn }: { turn: Turn }) {
  const sources = turn.found?.sources ?? [];
  const byNumber = new Map(sources.map((s) => [s.n, s]));
  const cited = new Set(turn.done?.citations ?? []);
  const citedSources = sources.filter((s) => cited.has(s.n));

  return (
    <section className="turn">
      <div className="question">{turn.question}</div>
      <div className="answer">
        {turn.answer && <AnswerText text={turn.answer} sources={byNumber} />}
        {turn.streaming && (turn.answer ? <span className="cursor" /> : <span className="muted">ищу в документах…</span>)}
        {turn.error && <div className="error">{turn.error}</div>}
      </div>

      {citedSources.length > 0 && (
        <div className="cited">
          {citedSources.map((s) => (
            <PdfLink key={s.n} source={s} className="cite-card">
              <b>[{s.n}]</b> {s.fileName} · стр. {s.page}
            </PdfLink>
          ))}
        </div>
      )}

      {turn.found && sources.length > 0 && <SourceList found={turn.found} cited={cited} timing={turn.done} />}
    </section>
  );
}
