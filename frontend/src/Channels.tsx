import {useEffect,useState} from 'react'
import {Dialog,Info} from './ChannelUI'
import {Toggle,ThemeContext,ThemeFactory} from '@skbkontur/react-ui'
import {Navigate,useLocation} from 'react-router'
import {ApiError,latest,request} from './api'
import {State} from './State'
import {Connection,type Ticket} from './Connection'
import './channels.css'

const switchTheme=ThemeFactory.create({toggleContainerBgChecked:'#0072c6',toggleWidthMedium:'40px',toggleHeightMedium:'22px'})
type Channel={id:string,name:string,type:'Telegram',isEnabled:boolean}
type Failure=(error:unknown)=>boolean
function Settings({channel,path,close,done,fail}:{
  channel:Channel,path:string,close:()=>void,done:()=>void,fail:Failure
}){
  const [name,setName]=useState(channel.name)
  const [enabled,toggle]=useState(channel.isEnabled)
  const [remove,confirm]=useState(false)
  const [busy,wait]=useState(false)
  const [error,warn]=useState('')
  function cancel(){warn('');if(remove)confirm(false);else close()}
  async function save(){
    if(busy)return
    const trimmed=name.trim()
    const patch:Partial<Channel>={}
    if(!remove){
      if(trimmed!==channel.name){
        if(!trimmed || trimmed.length>100)return warn('Введите от 1 до 100 символов')
        patch.name=trimmed
      }
      if(enabled!==channel.isEnabled)patch.isEnabled=enabled
      if(!Object.keys(patch).length)return close()
    }
    wait(true)
    try{
      await request(path+'/'+channel.id,remove?'DELETE':'PATCH',remove?undefined:patch)
      done()
    }catch(e){
      if(!fail(e))warn('Не удалось подтвердить изменение. Закройте окно и обновите список.')
    }finally{wait(false)}
  }
  return <Dialog key={String(remove)} title={remove?'Удалить канал?':'Настройки канала'} busy={busy} close={cancel}>
    <form onSubmit={event=>{event.preventDefault();void save()}}>
      {remove?<p>Канал исчезнет из списка. История сохранится.<br/>Ожидающие сообщения ещё могут прийти.</p>:<>
        <label htmlFor="channelName">Название в K.Alert</label>
        <input id="channelName" value={name} disabled={busy} onChange={event=>{setName(event.target.value);warn('')}}/>
        <div className="setting">
          <ThemeContext.Provider value={switchTheme}><Toggle size="medium" aria-label="Канал включён" checked={enabled} onValueChange={toggle} disabled={busy}/></ThemeContext.Provider>
          {enabled?'Канал включён. Новые сообщения будут отправляться сюда.':'Канал отключён. Новые сообщения сюда не отправляются.'}
          <br/>История сохранится после отключения.
        </div>
        <button type="button" className="remove" disabled={busy} onClick={()=>{warn('');confirm(true)}}>Удалить канал</button>
      </>}
      {error && <div role="alert">{error}</div>}
      <div className="actions">
        <button className={remove?'primary danger':'primary'} disabled={busy}>{remove?'Удалить':'Сохранить'}</button>
        <button type="button" disabled={busy} onClick={cancel}>Отмена</button>
      </div>
    </form>
  </Dialog>
}

export function Channels({id,owner}:{id:string,owner:boolean}){
  const location=useLocation()
  const selectedChannel = new URLSearchParams(location.search).get('channel')
  const base='/teams/'+id
  const path=base+'/channels'
  const connections=base+'/telegram-chat-connection-requests'
  const [items,set]=useState<Channel[]>()
  const [version,refresh]=useState(0)
  const [edit,select]=useState<Channel>()
  const [ticket,open]=useState<Ticket>()
  const [busy,wait]=useState(false)
  const [error,warn]=useState('')
  const [denied,deny]=useState(false)
  const [guest,login]=useState(false)
  const [notice,setNotice]=useState<'deleted'|'completed'>()
  function fail(e:unknown){
    if(!(e instanceof ApiError))return false
    if(e.status===401)login(true)
    else if(e.kind==='forbidden'||e.problem.code==='team_not_found')deny(true)
    else if(e.status===409 && e.problem.code==='delivery_channel_deleted'){
      reload()
      setNotice('deleted')
    }
    else if(e.problem.code==='channel_not_found'){select(undefined);reload();warn('Канал больше недоступен.')}
    else return false
    return true
  }
  function reload(){
    setNotice(undefined)
    select(undefined);open(undefined);warn('');set(undefined);refresh(n=>n+1)
  }
  useEffect(()=>latest(signal=>request<{items:Channel[]}>(path,'GET',undefined,signal),
    result=>set(result.items),e=>{if(!fail(e))warn('Не удалось загрузить каналы')}),[path,version])
  async function start(channel?:Channel){
    if(busy)return
    setNotice(undefined)
    wait(true);warn('')
    try{
      if(channel)select(await request<Channel>(path+'/'+channel.id))
      else open(await request<Ticket>(connections,'POST'))
    }catch(e){
      if(!fail(e))warn(channel?'Не удалось получить настройки':'Не удалось создать ссылку. Попробуйте ещё раз.')
    }finally{wait(false)}
  }
  if(guest)return <Navigate to="/login" replace state={{from:location.pathname}}/>
  if(denied)return <State title="Права доступа изменились" retry={()=>window.location.reload()}/>
  if(ticket)return <Connection key={ticket.id} ticket={ticket} path={connections} close={reload}
    onAlreadyCompleted={()=>{reload();setNotice('completed')}}
    fail={fail} restart={()=>start()} starting={busy} startError={error}/>
  return <>
    <div className="row"><div><h1>Каналы доставки</h1>Сообщения отправляются во все активные чаты команды.</div>
      {owner && <button className="primary addChannel" disabled={busy} onClick={()=>start()}>
        <img src="/588-1.svg" alt=""/>Подключить Telegram-чат</button>}
    </div>
    {items && notice==='deleted' && <div role="alert" className="versionWarning">
      <strong>Канал уже удалён</strong><br/>Другой пользователь удалил этот канал. Список каналов обновлён.
    </div>}
    {items && notice==='completed' && <div role="status">
      <Info title="Подключение уже завершено">Заявка на подключение Telegram-чата уже выполнена. Список каналов обновлён.</Info>
    </div>}
    {error && <State title={error} retry={reload}/>}
    {!items && !error && <State title="Загружаем каналы…"/>}
    {items && selectedChannel && !items.some(channel => channel.id === selectedChannel) &&
      <p role="status">Канал больше не отображается в списке. Его история сохранена.</p>}
    {items && (items.length===0?<State title="Пока нет подключённых чатов"/>:<>
      <table className="channels"><thead><tr><th>Telegram-чат</th><th>Тип</th><th>Состояние</th>{owner && <th>Действия</th>}</tr></thead>
        <tbody>{items.map(c=><tr key={c.id} className={c.id === selectedChannel ? 'selectedChannel' : undefined}>
          <td>{c.name}<div>Групповой чат</div></td><td>{c.type}</td>
          <td><small className={c.isEnabled?'active':'paused'}>{c.isEnabled?'Активен':'Отключён'}</small></td>
          {owner && <td><button disabled={busy} onClick={()=>start(c)}>Настроить</button></td>}
        </tr>)}</tbody>
      </table>
      <Info title="Отключение влияет на будущие срабатывания">
        Уже созданные задания продолжают обрабатываться. История доставок сохраняется.</Info>
    </>)}
    {edit && <Settings channel={edit} path={path} fail={fail} close={()=>select(undefined)} done={reload}/>}
  </>
}


