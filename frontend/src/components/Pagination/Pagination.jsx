import { useEffect, useMemo, useState } from "react";

export const PAGE_SIZE = 25;

// Client-side paging for tables whose full result set is already in memory. Returns the rows
// for the current page plus a <Pagination> element to render under the table. Resets to the
// first page whenever the underlying list changes (new filter, fresh load).
export function usePagination(items, pageSize = PAGE_SIZE) {
  const [page, setPage] = useState(1);
  const pageCount = Math.max(1, Math.ceil(items.length / pageSize));

  useEffect(() => {
    setPage(1);
  }, [items]);

  const pageItems = useMemo(() => items.slice((page - 1) * pageSize, page * pageSize), [items, page, pageSize]);

  const pagination = (
    <Pagination page={Math.min(page, pageCount)} pageCount={pageCount} total={items.length} pageSize={pageSize} onChange={setPage} />
  );

  return { pageItems, pagination };
}

export default function Pagination({ page, pageCount, total, pageSize, onChange }) {
  if (total <= pageSize) return null;
  const from = (page - 1) * pageSize + 1;
  const to = Math.min(page * pageSize, total);
  return (
    <div className="pagination">
      <span className="pagination-info">
        Showing {from}–{to} of {total}
      </span>
      <div className="pagination-controls">
        <button type="button" className="btn btn-secondary btn-sm" disabled={page <= 1} onClick={() => onChange(page - 1)}>
          Previous
        </button>
        <span className="pagination-page">
          Page {page} of {pageCount}
        </span>
        <button type="button" className="btn btn-secondary btn-sm" disabled={page >= pageCount} onClick={() => onChange(page + 1)}>
          Next
        </button>
      </div>
    </div>
  );
}
