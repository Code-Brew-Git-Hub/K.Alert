import {useEffect,useEffectEvent,useState} from 'react'
import {IconSecurityShieldCheckRegular24} from '@skbkontur/icons/IconSecurityShieldCheckRegular24'
import {ApiError,request} from './api'
import {Dialog,Info} from './ChannelUI'

type Progress={
  id:string,expiresAt:string,chatTitle?:string,chatId?:string,
  status:'WaitingForChat'|'WaitingForConfirmation'|'Completed'|'Expired'
}
export type Ticket=Progress & {connectUrl:string}
type Props={
  onAlreadyCompleted:()=>void,
  ticket:Ticket,path:string,close:()=>void,fail:(error:unknown)=>boolean,
  restart:()=>void,starting:boolean,startError:string
}

export function Connection({ticket,path,close,onAlreadyCompleted,fail,restart,starting,startError}:Props){
  const [state,set]=useState<Progress>(ticket)
  const [now,tick]=useState(Date.now)
  const [sending,wait]=useState(false)
  const [problem,warn]=useState('')
  const [offline,pause]=useState(false)
  const [alreadyCompleted,setAlreadyCompleted]=useState(false)
  const [sent,accepted]=useState(false)
  const url=path+'/'+ticket.id
  const deadline=Date.parse(state.expiresAt)
  const expired=state.status==='Expired'
  const chosen=state.status==='WaitingForConfirmation'
  const canSend=chosen && !alreadyCompleted && now<deadline && !offline && !sending && !starting && !sent
  const local=['localhost','127.0.0.1'].includes(location.hostname) && /^https:\/\/t\.me\/kalert_test_bot\?/i.test(ticket.connectUrl)
  const valid=/^https:\/\/t\.me\/\w+\?startgroup=[\w-]+$/.test(ticket.connectUrl)
  const minutes=Math.max(0,Math.ceil((deadline-now)/60000))
  const finish=useEffectEvent(alreadyCompleted ? onAlreadyCompleted : close)
  const handle=useEffectEvent(fail)

  useEffect(()=>{
    if(expired || sending || offline || starting)return
    const controller=new AbortController()
    let timer:number
    let reading=false
    async function check(){
      if(reading||document.hidden)return
      reading=true
      window.clearTimeout(timer)
      try{
        const data=await request<Progress>(url,'GET',undefined,controller.signal)
        if(controller.signal.aborted)return
        if(data.status==='Completed')return finish()
        set(data)
        tick(Date.now())
        if(data.status==='Expired'){warn('');return}
        timer=window.setTimeout(check,Math.min(4000,Math.max(1000,deadline-Date.now())))
      }catch(e){
        if(controller.signal.aborted || handle(e))return
        if(e instanceof ApiError && e.status===404){
          set(s=>({...s,status:'Expired'}));warn('')
        }else pause(true)
      }finally{reading=false}
    }
    void check()
    const clock=setInterval(()=>tick(Date.now()),1000)
    window.addEventListener('focus',check)
    document.addEventListener('visibilitychange',check)
    return ()=>{
      controller.abort();clearTimeout(timer);clearInterval(clock)
      window.removeEventListener('focus',check)
      document.removeEventListener('visibilitychange',check)
    }
  },[url,deadline,sending,expired,offline,starting])

  async function confirm(){
    if(!canSend || Date.now()>=deadline || local || !valid)return
    wait(true);warn('')
    try{
      await request(url+'/confirm','POST')
      accepted(true)
    }catch(e){
      if(fail(e))return
      const code=e instanceof ApiError?e.problem.code:''
      if(e instanceof ApiError && e.status===409 && code==='connection_request_already_completed'){
        // После конфликта проверяем результат через GET без повторной отправки сообщения.
        warn('')
        setAlreadyCompleted(true)
        accepted(true)
        return
      }
      if(code==='connection_request_expired'||code==='connection_request_not_found')set({...state,status:'Expired'})
      else if(code==='chat_not_selected')set(ticket)
      else if(code==='telegram_chat_unavailable')warn('Бот не может отправить тестовое сообщение. Разрешите отправку сообщений в выбранной группе.')
      else if(code==='telegram_temporarily_unavailable')warn('Telegram временно недоступен. Попробуйте чуть позже.')
      else warn('Результат неизвестен. Повторная проверка может отправить ещё одно сообщение.')
    }finally{wait(false)}
  }
  if(alreadyCompleted && !expired)return <>
    <h1>Подключение уже завершено</h1>
    <p role="status">Заявка уже выполнена. Уточняем состояние канала.</p>
    {offline && <p role="alert">Не удалось проверить состояние. <button onClick={()=>pause(false)}>Повторить загрузку</button></p>}
    <button onClick={close}>К списку каналов</button>
  </>
  return <>
    <div className="row"><div><h1>Подключить Telegram-чат</h1>Выберите группу в Telegram и подтвердите её в K.Alert.</div></div>
    <div className="connect">
      <section>
        <h2>Выберите группу</h2>
        <p>Добавьте бота K.Alert в нужный групповой чат.</p>
        {local || !valid?<p role="status">{local?'В локальном Docker используется заглушка. Выбор группы в Telegram недоступен.':'Ссылка недоступна. Создайте новую.'}</p>:
          expired || minutes===0 ? null : chosen ? <button className="primary choose" disabled={sending || starting || sent} onClick={restart}><img src="/627-5.svg" alt=""/>Выбрать другой чат</button> :
          <a className="primary choose" target="_blank" rel="noopener noreferrer" href={ticket.connectUrl}>
            <img src="/627-5.svg" alt=""/>Выбрать чат в Telegram</a>}
        <hr/>
        <h2>Подтвердите подключение</h2>
        {expired?<p>Срок ссылки истёк.</p>:sent?<p>Проверяем результат подключения…</p>:chosen?
          <>Выбран чат «{state.chatTitle || state.chatId}».<p>K.Alert отправит тестовое сообщение.</p></>:
          <p>Ожидаем выбора группы в Telegram.</p>}
        {!expired && <Info title={minutes?'Ссылка действует ещё '+minutes+' мин.':'Проверяем срок ссылки…'}>
          Для выбора другой группы создайте новую ссылку.</Info>}
        {offline && <p role="alert">Не удалось проверить состояние. <button onClick={()=>pause(false)}>Повторить загрузку</button></p>}
        {startError && <p role="alert">{startError}</p>}
        <div className="actions">
          {!expired && valid && !local && <button className="primary" disabled={!canSend} onClick={confirm}>
            {sending?'Проверяем…':'Проверить и подключить'}</button>}
          {(expired || !valid) && <button className="primary" disabled={starting} onClick={restart}>Создать новую ссылку</button>}
          <button disabled={sending || starting} onClick={close}>Отмена</button>
        </div>
      </section>
      <section><IconSecurityShieldCheckRegular24/><h2>Проверьте права бота</h2>
        <p>Бот должен иметь возможность отправлять сообщения в группу.</p>
        {!chosen && !expired && valid && !local && <button disabled={sending || starting || sent} onClick={restart}>Создать новую ссылку</button>}
      </section>
    </div>
    {problem && !expired && <Dialog title="Не удалось подключить чат" busy={sending} close={()=>warn('')}>
      <p>{problem}<br/>Повторная проверка доступна до {new Date(deadline).toLocaleTimeString('ru',{hour:'2-digit',minute:'2-digit'})}.</p>
      <div className="actions">
        <button className="primary" disabled={!canSend} onClick={confirm}>Повторить проверку</button>
        <button onClick={()=>warn('')}>Отмена</button>
      </div>
    </Dialog>}
  </>
}

