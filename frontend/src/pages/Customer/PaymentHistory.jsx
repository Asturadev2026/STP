import { useEffect, useState } from "react";
import { getMyPayments } from "../../api/bulkPaymentApi";
import { usePagination } from "../../components/Pagination/Pagination";
import { statusLabel } from "../../utils/format";

const STATUS_BADGE = {
  AWAITING_APPROVAL: "badge-warning",
  PROCESSING: "badge-warning",
  COMPLETED: "badge-success",
  FAILED: "badge-error",
  REJECTED: "badge-error",
  EXPIRED: "badge-error",
};

export default function PaymentHistory() {
  const [jobs, setJobs] = useState([]);
  const { pageItems: pagedJobs, pagination } = usePagination(jobs);

  useEffect(() => {
    getMyPayments().then(setJobs).catch(() => setJobs([]));
  }, []);

  return (
    <div className="page">
      <h1>Payment history</h1>
      <div className="card">
        <div className="table-wrap"><table className="data-table">
          <thead>
            <tr>
              <th>Job ID</th>
              <th>Currency</th>
              <th>Rows</th>
              <th>Success</th>
              <th>Failed</th>
              <th>Status</th>
              <th>Submitted</th>
            </tr>
          </thead>
          <tbody>
            {pagedJobs.map((job) => (
              <tr key={job.id}>
                <td>{job.id.slice(0, 8)}…</td>
                <td>{job.currency}</td>
                <td>{job.total_rows}</td>
                <td>{job.success_count}</td>
                <td>{job.failed_count}</td>
                <td>
                  {job.status === "AWAITING_APPROVAL" && job.compliance_status !== "CLEAR" ? (
                    <span className="badge badge-warning">Under review</span>
                  ) : (
                    <span className={`badge ${STATUS_BADGE[job.status] || "badge-neutral"}`}>{statusLabel(job.status)}</span>
                  )}
                </td>
                <td className="nowrap">{new Date(job.created_at).toLocaleString()}</td>
              </tr>
            ))}
            {jobs.length === 0 && (
              <tr>
                <td colSpan={7} style={{ textAlign: "center", color: "var(--color-text-light)" }}>
                  No bulk payments yet.
                </td>
              </tr>
            )}
          </tbody>
        </table></div>
        {pagination}
      </div>
    </div>
  );
}
