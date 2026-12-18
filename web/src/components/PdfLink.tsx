import type { ReactNode } from "react";
import { pdfUrl, type Source } from "../api";

interface Props {
  source: Source;
  className?: string;
  title?: string;
  children: ReactNode;
}

/** Ссылка на PDF, открытый на странице фрагмента. */
export function PdfLink({ source, className, title, children }: Props) {
  return (
    <a href={pdfUrl(source)} target="_blank" rel="noreferrer" className={className} title={title}>
      {children}
    </a>
  );
}
