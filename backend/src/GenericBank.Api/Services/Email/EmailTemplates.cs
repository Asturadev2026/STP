using System.Net;
using System.Text;

namespace GenericBank.Api.Services.Email;

/// <summary>One row of the payment-details table in <see cref="EmailTemplates.StpPaymentResult"/>.
/// SwiftMessage is only set for a SUCCESS row — it's the raw text an LLM generated for that
/// specific remittance (see Services.Llm.ISwiftMessageGenerator), embedded as-is.</summary>
public record StpPaymentResultRow(
    string BeneficiaryName,
    decimal Amount,
    string Currency,
    string Status,
    string? RemittanceId,
    string? Reason,
    string? SwiftMessage);

/// <summary>Generic HTML email bodies, all parameterized by the configured bank display name.</summary>
public static class EmailTemplates
{
    public static string Otp(string bankName, string code, int expiryMinutes) =>
        $"<p>Your {bankName} one-time verification code is: <strong>{code}</strong></p><p>It expires in {expiryMinutes} minutes.</p>";

    public static string TemporaryPassword(string bankName, string username, string tempPassword) =>
        $"<p>Your {bankName} account has been created.</p>" +
        $"<p>Username: <strong>{username}</strong><br/>Temporary password: <strong>{tempPassword}</strong></p>" +
        $"<p>You will be asked to change it on first login.</p>";

    public static string PasswordResetByAdmin(string bankName, string username, string tempPassword) =>
        $"<p>Your {bankName} password has been reset by an administrator.</p>" +
        $"<p>Username: <strong>{username}</strong><br/>Temporary password: <strong>{tempPassword}</strong></p>" +
        $"<p>You will be asked to change it on next login.</p>";

    public static string ForgotPasswordReset(string bankName, string username, string tempPassword) =>
        $"<p>We received a request to reset your {bankName} password.</p>" +
        $"<p>Username: <strong>{username}</strong><br/>Temporary password: <strong>{tempPassword}</strong></p>" +
        $"<p>You will be asked to change it on next login. If you didn't request this, please contact your administrator.</p>";

    public static string ApprovalNeeded(string bankName, Guid jobId, decimal totalAmount, string currency) =>
        $"<p>A bulk payment of <strong>{totalAmount} {currency}</strong> (job {jobId}) is awaiting your approval.</p>" +
        $"<p>— {bankName}</p>";

    public static string ApprovalDecision(string bankName, Guid jobId, bool approved, string? reason) =>
        approved
            ? $"<p>Your bulk payment (job {jobId}) has been approved and is now processing.</p><p>— {bankName}</p>"
            : $"<p>Your bulk payment (job {jobId}) was rejected.</p><p>Reason: {reason}</p><p>— {bankName}</p>";

    public static string JobCompleted(string bankName, Guid jobId, int successCount, int failedCount) =>
        $"<p>Your bulk payment (job {jobId}) has finished processing.</p>" +
        $"<p>{successCount} succeeded, {failedCount} failed.</p><p>— {bankName}</p>";

    public static string AccountLocked(string bankName) =>
        $"<p>Your {bankName} account has been locked due to too many failed login attempts. Contact your administrator to unlock it.</p>";

    public static string MaintenanceModeChanged(string bankName, bool enabled, string? message) =>
        enabled
            ? $"<p><strong>{bankName} is now in maintenance mode.</strong></p>" +
              $"<p>Sign-in is temporarily unavailable for all accounts except Super Admin.</p>" +
              (string.IsNullOrWhiteSpace(message) ? "" : $"<p>{message}</p>")
            : $"<p><strong>{bankName} maintenance mode has ended.</strong></p><p>Sign-in is available again as normal.</p>";

    public static string StpPaymentResult(
        string bankName,
        string customerUsername,
        string? customerId,
        string remitterAccountId,
        Guid jobId,
        DateTimeOffset submittedAt,
        int totalRows,
        int successCount,
        int failedCount,
        IReadOnlyList<StpPaymentResultRow> rows)
    {
        string Enc(string? s) => WebUtility.HtmlEncode(s ?? "");

        var sb = new StringBuilder();
        sb.Append($"<h2>{Enc(bankName)} — STP Payment Result [Payment Team]</h2>");

        sb.Append("<h3>Customer Information</h3>");
        sb.Append("<table cellpadding=\"4\">");
        sb.Append($"<tr><td>Customer Username</td><td><strong>{Enc(customerUsername)}</strong></td></tr>");
        sb.Append($"<tr><td>Customer ID</td><td><strong>{Enc(customerId)}</strong></td></tr>");
        sb.Append($"<tr><td>Account Number</td><td><strong>{Enc(remitterAccountId)}</strong></td></tr>");
        sb.Append($"<tr><td>Job ID</td><td><strong>{jobId}</strong></td></tr>");
        sb.Append($"<tr><td>Submitted At</td><td><strong>{submittedAt:dd MMM yyyy HH:mm} UTC</strong></td></tr>");
        sb.Append("</table>");

        sb.Append(
            $"<p><strong>{totalRows}</strong> TOTAL &nbsp;&nbsp; " +
            $"<strong>{successCount}</strong> SUCCESSFUL &nbsp;&nbsp; " +
            $"<strong>{failedCount}</strong> FAILED</p>");

        sb.Append("<h3>Payment Details</h3>");
        sb.Append("<table border=\"1\" cellpadding=\"6\" style=\"border-collapse:collapse;width:100%\">");
        sb.Append("<tr><th>#</th><th>Beneficiary</th><th>Amount</th><th>Currency</th><th>Status</th><th>Remittance ID</th><th>Reason</th></tr>");
        for (var i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            sb.Append(
                $"<tr><td>{i + 1}</td><td>{Enc(r.BeneficiaryName)}</td><td>{r.Amount}</td><td>{Enc(r.Currency)}</td>" +
                $"<td>{Enc(r.Status)}</td><td>{(string.IsNullOrEmpty(r.RemittanceId) ? "-" : Enc(r.RemittanceId))}</td>" +
                $"<td>{(string.IsNullOrEmpty(r.Reason) ? "-" : Enc(r.Reason))}</td></tr>");

            if (!string.IsNullOrEmpty(r.SwiftMessage))
            {
                sb.Append(
                    "<tr><td colspan=\"7\"><strong>SWIFT Message:</strong><br/>" +
                    $"<code style=\"word-break:break-all;font-size:12px\">{Enc(r.SwiftMessage)}</code></td></tr>");
            }
        }
        sb.Append("</table>");

        return sb.ToString();
    }
}
