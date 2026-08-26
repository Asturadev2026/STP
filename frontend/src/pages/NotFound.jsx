import { Link } from "react-router-dom";

export default function NotFound() {
  return (
    <div className="page-narrow" style={{ textAlign: "center" }}>
      <h1>404</h1>
      <p style={{ marginBottom: 16 }}>Page not found.</p>
      <Link to="/" className="btn btn-primary">
        Go home
      </Link>
    </div>
  );
}
