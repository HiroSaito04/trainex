import "../../assets/styles/components/TechPopupPanel.css";
export default function TechPopupPanel({className="",title,message,warning=false,actionLabel,onAction,children}) {
  return <section className={`tx-tech-popup ${warning?"tx-tech-warning":""} ${className}`} role={warning?"alert":"status"}>
    <div className="tx-tech-content">
      {title && <small>{title}</small>}
      {message && <p>{message}</p>}
      {children}
      {actionLabel && <button type="button" onClick={onAction}>{actionLabel}</button>}
    </div>
  </section>;
}
