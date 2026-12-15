/** One number tile inside a `.stats` grid; `tone` (success, danger, info, muted) colours its edge. */
export default function Stat({ label, value, tone }) {
  return (
    <div className={tone ? `stat stat-${tone}` : "stat"}>
      <div className="stat-value">{value}</div>
      <div className="stat-label">{label}</div>
    </div>
  );
}
