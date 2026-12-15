/** Navy header strip with the product name; `children` (the signed-in user's menu) sit on the right. */
export function AppHeader({ children }) {
  return (
    <header className="app-header">
      <div className="brand">
        <span className="brand-mark" aria-hidden="true">
          ES
        </span>
        <span className="brand-text">
          <span className="brand-name">ExamSphere</span>
          <span className="brand-subtitle">Online Examination &amp; Monitoring System</span>
        </span>
      </div>
      {children}
    </header>
  );
}
