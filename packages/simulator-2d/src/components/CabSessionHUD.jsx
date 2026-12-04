/** Small SVG icons avoid third-party dependencies and scale cleanly on mobile. */
function HUDIcon({name}){
  const common={width:18,height:18,viewBox:'0 0 24 24',fill:'none',stroke:'currentColor',strokeWidth:2,strokeLinecap:'round',strokeLinejoin:'round','aria-hidden':true};
  switch(name){
    case 'play':return <svg {...common}><path d="M8 5 19 12 8 19Z" fill="currentColor" stroke="none"/></svg>;
    case 'pause':return <svg {...common}><rect x="6" y="5" width="4" height="14" rx="1" fill="currentColor" stroke="none"/><rect x="14" y="5" width="4" height="14" rx="1" fill="currentColor" stroke="none"/></svg>;
    case 'restart':return <svg {...common}><path d="M3 11a9 9 0 1 1 2.8 6.5"/><path d="M3 4v7h7"/></svg>;
    case 'stop':return <svg {...common}><rect x="6" y="6" width="12" height="12" rx="1.5" fill="currentColor" stroke="none"/></svg>;
    case 'expand':return <svg {...common}><path d="M8 3H3v5M16 3h5v5M3 16v5h5M21 16v5h-5"/></svg>;
    case 'collapse':return <svg {...common}><path d="M3 9h6V3M21 9h-6V3M3 15h6v6M21 15h-6v6"/></svg>;
    default:return null;
  }
}

export function GameHUDButton({icon,label,variant='',disabled=false,onClick,title}){
  return <button type="button" className={`t2d-hud-button ${variant}`} disabled={disabled}
    onClick={onClick} title={title??label} aria-label={label}>
    <HUDIcon name={icon}/>
    <span>{label}</span>
  </button>;
}

export function CabSessionHUD({status='IDLE',busy=false,onAction}){
  const running=status==='RUNNING',paused=status==='PAUSED';
  return <div className="t2d-session-hud" role="group" aria-label="Train simulation session">
    <div className={`t2d-session-indicator ${running?'is-live':paused?'is-paused':''}`} aria-live="polite">
      <span className="t2d-session-led" aria-hidden="true"/>
      <span className="t2d-session-caption">SESSION</span>
      <strong>{status??'IDLE'}</strong>
    </div>
    <div className="t2d-session-actions">
      <GameHUDButton icon="play" label={paused?'Resume':'Start'} variant="t2d-session-start"
        disabled={busy||running} onClick={()=>onAction(paused?'resume':'start')}/>
      <GameHUDButton icon="pause" label="Pause" variant="t2d-session-pause"
        disabled={busy||!running} onClick={()=>onAction('pause')}/>
      <GameHUDButton icon="restart" label="Reset" variant="t2d-session-reset"
        disabled={busy||(!running&&!paused)} onClick={()=>onAction('reset')}/>
      <GameHUDButton icon="stop" label="End" variant="t2d-session-end"
        disabled={busy||(!running&&!paused)} onClick={()=>onAction('end')}/>
    </div>
  </div>;
}

