import panel from '../assets/displays-only.svg?url';
import CabLiveOverlay from './CabLiveOverlay.jsx';
const layout={width:5503,height:1725,screens:[{x:363.267,y:819.573,w:1468,h:710},{x:3652.625,y:804.4125,w:1500,h:727}]};
export default function DisplaysOnly({state,sessionStatus,clock}){
 return <section className="t2d-displays-only" aria-label="Read-only train displays and indicators">
  <div className="t2d-display-panel">
   <img className="t2d-display-art" src={panel} alt="Driver display panel" draggable={false}/>
   <CabLiveOverlay state={state} sessionStatus={sessionStatus} clock={clock} layout={layout}/>
  </div>
 </section>;
}
