import { readSse } from "./sse";

export type SearchMode = "Hybrid" | "Vector" | "Fts";

export interface Source {
  n: number;
  chunkId: number;
  documentId: number;
  fileName: string;
  title: string;
  header: string;
  page: number;
  content: string;
  score: number;
  vectorRank: number | null;
  ftsRank: number | null;
}

export interface SourcesEvent {
  mode: SearchMode;
  variant: string;
  retrievalMs: number;
  sources: Source[];
}

export interface DoneEvent {
  citations: number[];
  retrievalMs: number;
  firstTokenMs: number | null;
  generationMs: number;
  totalMs: number;
}

export interface ChatHandlers {
  onSources: (e: SourcesEvent) => void;
  onDelta: (text: string) => void;
  onDone: (e: DoneEvent) => void;
}

export const pdfUrl = (s: Pick<Source, "documentId" | "page">) => `/api/docs/${s.documentId}/file#page=${s.page}`;

/** Больше сервер не примет (Rag:MaxTopK): длинный промпт не влезает в контекст модели. */
export const MAX_K = 14;

/** POST /api/chat: ответ приходит событиями sources → delta… → done (или error). */
export async function streamChat(
  body: { question: string; mode: SearchMode; k: number },
  handlers: ChatHandlers,
  signal: AbortSignal,
): Promise<void> {
  const res = await fetch("/api/chat", {
    method: "POST",
    headers: { "Content-Type": "application/json", Accept: "text/event-stream" },
    body: JSON.stringify(body),
    signal,
  });
  if (!res.ok || !res.body) throw new Error(`HTTP ${res.status}: ${await res.text()}`);

  for await (const { event, data } of readSse(res.body)) {
    const payload = JSON.parse(data);
    if (event === "sources") handlers.onSources(payload);
    else if (event === "delta") handlers.onDelta(payload.text);
    else if (event === "error") throw new Error(payload.message);
    else if (event === "done") {
      handlers.onDone(payload);
      return;
    }
  }
  throw new Error("Соединение прервано, ответ неполный.");
}
