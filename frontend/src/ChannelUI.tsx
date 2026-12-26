import {useEffect,useRef,type ReactNode} from 'react'
import {IconInfoCircleRegular16} from '@skbkontur/icons/IconInfoCircleRegular16'

export function Info({title,children}:{title:string,children:ReactNode}){
  return <div className="channelInfo"><IconInfoCircleRegular16/>{title}<div>{children}</div></div>
}
export function Dialog({title,busy,close,children}:{title:string,busy:boolean,close:()=>void,children:ReactNode}){
  const ref=useRef<HTMLDialogElement>(null)
  useEffect(()=>{
    const dialog=ref.current!
    dialog.showModal()
    return ()=>dialog.close()
  },[])
  return <dialog className="createTeam channelDialog" ref={ref} aria-labelledby="dialogTitle"
    onCancel={event=>{event.preventDefault();if(!busy)close()}}>
    <h2 id="dialogTitle">{title}</h2>
    <button className="dismiss" aria-label="Закрыть" disabled={busy} onClick={close}>×</button>
    {children}
  </dialog>
}


