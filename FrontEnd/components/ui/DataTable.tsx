"use client";

import type { ReactNode } from "react";

import { useListWindow } from "./ResponsiveList";

export type Column<T> = {
  /** Header text; an empty header puts the cell in the card footer on phones (actions). */
  header: ReactNode;
  cell: (row: T) => ReactNode;
  end?: boolean;
  /** Hide this column inside the phone card body. */
  hideOnCard?: boolean;
};

/** Table on desktop/tablet, stacked cards on phones (first column is the card title). */
export default function DataTable<T>({
  columns,
  rows,
  rowKey,
  scroll,
  empty,
  caption,
  pageSize,
  resetKey,
}: {
  columns: Column<T>[];
  rows: T[];
  rowKey: (row: T, index: number) => string | number;
  /** When set, never switch to cards; the table scrolls sideways with this min width. */
  scroll?: number;
  empty?: ReactNode;
  caption?: string;
  pageSize?: number | false;
  resetKey?: string;
}) {
  const { visible, offset, setAnchor, controls } = useListWindow(rows, pageSize, resetKey);
  if (rows.length === 0 && empty) return <>{empty}</>;

  const table = (
    <table className="tbl" style={scroll ? { minWidth: scroll } : undefined}>
      {caption ? <caption className="sr-only">{caption}</caption> : null}
      <thead>
        <tr>
          {columns.map((c, i) => (
            <th key={i} className={c.end ? "t-end" : undefined} scope="col">
              {c.header}
            </th>
          ))}
        </tr>
      </thead>
      <tbody>
        {visible.map((r, ri) => (
          <tr key={rowKey(r, offset + ri)}>
            {columns.map((c, i) => (
              <td key={i} className={c.end ? "t-end" : undefined}>
                {c.cell(r)}
              </td>
            ))}
          </tr>
        ))}
      </tbody>
    </table>
  );

  const anchor = controls ? <div ref={setAnchor} className="list-anchor" aria-hidden="true" /> : null;
  if (scroll) return <>{anchor}<div className="tbl-w">{table}</div>{controls}</>;

  return (
    <>
      {anchor}
      <div className="tbl-w mcards">{table}</div>
      <div className="mlist">
        {visible.map((r, ri) => {
          const body: ReactNode[] = [];
          const foot: ReactNode[] = [];
          columns.forEach((c, i) => {
            if (i === 0) return;
            if (!c.header) foot.push(<span key={i}>{c.cell(r)}</span>);
            else if (!c.hideOnCard)
              body.push(
                <div key={i}>
                  <dt>{c.header}</dt>
                  <dd>{c.cell(r)}</dd>
                </div>
              );
          });
          return (
            <div className="mi" key={rowKey(r, offset + ri)}>
              <div>{columns[0].cell(r)}</div>
              {body.length ? <dl>{body}</dl> : null}
              {foot.length ? <div className="mi-f">{foot}</div> : null}
            </div>
          );
        })}
      </div>
      {controls}
    </>
  );
}
