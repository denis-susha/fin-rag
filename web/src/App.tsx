import { useEffect, useRef, useState } from "react";
import { MAX_K, streamChat, type SearchMode } from "./api";
import { TurnView, type Turn } from "./components/TurnView";

const DEFAULT_K = 12;

const EXAMPLES = [
  "Сколько стоит ежемесячное обслуживание карточки Visa Smart Gold?",
  "Какое единое вознаграждение в пакете Smart Platinum и как сделать его бесплатным?",
  "Сколько визитов в бизнес-лаунжи положено по Visa Smart Signature?",
  "Что такое Пауза в пакетах решений?",
];

/** Пустое или нечисловое поле → значение по умолчанию, остальное → допустимый диапазон. */
const parseK = (text: string) => Math.min(MAX_K, Math.max(1, Math.trunc(Number(text)) || DEFAULT_K));

export function App() {
  const [turns, setTurns] = useState<Turn[]>([]);
  const [input, setInput] = useState("");
  const [mode, setMode] = useState<SearchMode>("Hybrid");
  const [k, setK] = useState(String(DEFAULT_K));
  const abortRef = useRef<AbortController | null>(null);
  const bottomRef = useRef<HTMLDivElement>(null);
  const busy = turns.some((t) => t.streaming);

  useEffect(() => {
    bottomRef.current?.scrollIntoView({ behavior: "smooth", block: "end" });
  }, [turns]);

  const update = (id: number, patch: (t: Turn) => Partial<Turn>) =>
    setTurns((ts) => ts.map((t) => (t.id === id ? { ...t, ...patch(t) } : t)));

  async function ask(question: string) {
    question = question.trim();
    if (!question || busy) return;
    const id = Date.now();
    setTurns((ts) => [...ts, { id, question, answer: "", streaming: true }]);
    setInput("");

    const ctrl = new AbortController();
    abortRef.current = ctrl;
    try {
      await streamChat(
        { question, mode, k: parseK(k) },
        {
          onSources: (e) => update(id, () => ({ found: e })),
          onDelta: (text) => update(id, (t) => ({ answer: t.answer + text })),
          onDone: (e) => update(id, () => ({ done: e })),
        },
        ctrl.signal,
      );
    } catch (err) {
      if (!ctrl.signal.aborted) update(id, () => ({ error: err instanceof Error ? err.message : String(err) }));
    } finally {
      update(id, () => ({ streaming: false }));
      abortRef.current = null;
    }
  }

  return (
    <div className="app">
      <header>
        <div>
          <h1>Тарифы Альфа-Банка</h1>
          <span className="sub">локальный RAG · qwen2.5 + bge-m3 · pgvector</span>
        </div>
        <div className="controls">
          <label>
            поиск
            <select value={mode} onChange={(e) => setMode(e.target.value as SearchMode)}>
              <option value="Hybrid">hybrid (RRF)</option>
              <option value="Vector">vector</option>
              <option value="Fts">bm25</option>
            </select>
          </label>
          <label>
            k
            <input
              type="number"
              min={1}
              max={MAX_K}
              value={k}
              onChange={(e) => setK(e.target.value)}
              onBlur={() => setK(String(parseK(k)))}
            />
          </label>
        </div>
      </header>

      <main>
        {turns.length === 0 && (
          <div className="empty">
            <p>Спросите о тарифах карточек, пакетах решений или расчётно-кассовом обслуживании.</p>
            <div className="examples">
              {EXAMPLES.map((q) => (
                <button key={q} onClick={() => ask(q)}>
                  {q}
                </button>
              ))}
            </div>
          </div>
        )}
        {turns.map((t) => (
          <TurnView key={t.id} turn={t} />
        ))}
        <div ref={bottomRef} />
      </main>

      <form
        className="composer"
        onSubmit={(e) => {
          e.preventDefault();
          ask(input);
        }}
      >
        <textarea
          value={input}
          placeholder="Вопрос… (Enter — отправить, Shift+Enter — новая строка)"
          rows={2}
          onChange={(e) => setInput(e.target.value)}
          onKeyDown={(e) => {
            if (e.key === "Enter" && !e.shiftKey) {
              e.preventDefault();
              ask(input);
            }
          }}
        />
        {busy ? (
          <button type="button" className="stop" onClick={() => abortRef.current?.abort()}>
            Стоп
          </button>
        ) : (
          <button type="submit" disabled={!input.trim()}>
            Спросить
          </button>
        )}
      </form>
    </div>
  );
}
