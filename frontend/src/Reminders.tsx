import {RecentHistory} from './History'
import {useEffect,useState} from 'react'
import {Link,Navigate,useNavigate,useLocation,useSearchParams} from 'react-router'
import {ApiError,latest,request,type Page} from './api'
import {CreateReminder} from './CreateReminder'
import {Dialog} from './ChannelUI'
import {isDeletedReminder,managementError} from './management'
import {State} from './State'
import './reminders.css'

const labels={Active:'Активно',Paused:'На паузе',Completed:'Завершено'}
const units={Day:'дн.',Week:'нед.',Month:'мес.',Year:'г.'}
const repeats={Day:'Каждый день',Week:'Каждую неделю',Month:'Каждый месяц',Year:'Каждый год'}
export type Reminder={
  version:string,
  id:string,title:string,text:string,status:keyof typeof labels,
  startLocalDate:string,endLocalDate:string|null,localTime:string,timeZoneId:string,
  repeatUnit:'None'|keyof typeof units,repeatInterval:number|null,nextOccurrenceAt:string|null
}
function date(value:string){
  return new Date(value+'T00:00:00Z').toLocaleDateString('ru',{timeZone:'UTC',dateStyle:'long'})
}
function repeat(r:Reminder){
  if(r.repeatUnit==='None')return 'Однократно'
  return r.repeatInterval===1?repeats[r.repeatUnit]:'Раз в '+r.repeatInterval+' '+units[r.repeatUnit]
}
function zone(r:Reminder){
  const name=({'Asia/Yekaterinburg':'Екатеринбург','Europe/Moscow':'Москва'} as Record<string,string>)[r.timeZoneId]??r.timeZoneId
  if(!r.nextOccurrenceAt)return name
  try{
    const offset=new Intl.DateTimeFormat('en',{timeZone:r.timeZoneId,timeZoneName:'shortOffset'})
      .formatToParts(new Date(r.nextOccurrenceAt)).find(part=>part.type==='timeZoneName')?.value
    return offset?name+' · '+offset.replace('GMT','UTC'):name
  }catch{return name}
}
function next(r:Reminder){
  if(!r.nextOccurrenceAt)return '—'
  try{
    return new Date(r.nextOccurrenceAt).toLocaleString('ru',{timeZone:r.timeZoneId,
      day:'numeric',month:'long',year:'numeric',hour:'2-digit',minute:'2-digit',second:r.nextOccurrenceAt.slice(17,19)==='00'?undefined:'2-digit'})
  }catch{return r.nextOccurrenceAt}
}
function Badge({item}:{item:Reminder}){
  return <small className={item.status.toLowerCase()}>{labels[item.status]}</small>
}
function Detail({item:r,back,team,id,owner,userId,update}:{id:string,owner:boolean,userId:string,update:(value:Reminder)=>void,item:Reminder,back:string,team:string}){
  const navigate=useNavigate()
  const [deleted,setDeleted]=useState(false)
  const [editing,edit]=useState(false)
  const [action,ask]=useState<'pause'|'resume'|'delete'>()
  const [busy,wait]=useState(false)
  const [error,fail]=useState('')
  const path='/teams/'+id+'/reminders/'+r.id
  async function apply(){
    if(!action||busy)return
    wait(true)
    try{
      if(action==='delete'){
        await request(path+'?version='+encodeURIComponent(r.version),'DELETE')
        navigate(back,{replace:true})
      }else update(await request<Reminder>(path+'/'+action,'POST',{version:r.version}))
      fail('')
    }catch(e){
      if(isDeletedReminder(e))setDeleted(true)
      else fail(managementError(e,owner))
    }
    finally{wait(false);ask(undefined)}
  }
  if(deleted)return <>
    <h1>Напоминание уже удалено</h1>
    <p role="alert" className="versionWarning">Другой участник команды удалил это напоминание. Действия с ним больше недоступны.</p>
    <Link to={back} replace>Вернуться к списку напоминаний</Link>
  </>
  if(editing)return <CreateReminder {...{id,owner,userId,back}} edit={{item:r,finish:value=>{update(value);edit(false);fail('')}}}/>
  return <>
    <h1 className="remTitle">{r.title}</h1>
    <div className="remHint">Напоминание команды «{team}».</div>
    <div className="remBar"><Badge item={r}/><div className="manage">
      <button onClick={()=>edit(true)}>Редактировать</button>
      {r.status==='Active' && <button onClick={()=>ask('pause')}>На паузу</button>}
      {r.status==='Paused' && <button onClick={()=>ask('resume')}>Возобновить</button>}
      <button aria-label="Удалить напоминание" onClick={()=>ask('delete')}>Удалить</button>
    </div></div>
    {error && <p role="alert">{error} <button onClick={()=>window.location.reload()}>Обновить карточку</button></p>}
    {action && <Dialog title={{pause:'Приостановить напоминание?',resume:'Возобновить напоминание?',delete:'Удалить напоминание?'}[action]} busy={busy} close={()=>ask(undefined)}>
      <p>{action==='pause'?<>Во время паузы могут прийти только те сообщения, которые уже попали в очередь на отправку.<br/><br/>Когда вы снимете паузу, напоминание снова будет приходить по расписанию. Пропущенные сообщения не отправятся.</>:action==='resume'?'Пропущенные за время паузы сообщения не отправятся.':'Новые срабатывания прекратятся. История сохранится. Отменить удаление нельзя.'}</p>
      <div className="actions"><button disabled={busy} onClick={apply} className={action==='delete'?'primary danger':'primary'}>{busy?'Подождите…':{pause:'Приостановить',resume:'Возобновить',delete:'Удалить'}[action]}</button>
      <button disabled={busy} onClick={()=>ask(undefined)}>Отмена</button></div>
    </Dialog>}
    <div className="remDetail">
      <section><h2>Сообщение</h2><strong>{r.title}</strong>
        <div className="remText">{r.text}</div>
        <div className="remHint">В Telegram отправятся название и текст сообщения.</div>
      </section>
      <section><h2>Расписание</h2>
        <div className="remHint">Ближайшее срабатывание</div>
        <div className="remNext">{next(r)}</div>
        <div className="remHint">{zone(r)}</div>
        <p>{repeat(r)} · {date(r.startLocalDate)}, {r.localTime.endsWith(':00')?r.localTime.slice(0,5):r.localTime}</p>
        {r.repeatUnit!=='None' && (r.endLocalDate?'До '+date(r.endLocalDate)+' включительно':'Без даты окончания')}
        <p className="remHint">Все активные Telegram-чаты команды</p>
      </section>
    </div>
    <RecentHistory teamId={id} reminderId={r.id}/>
    <p><Link to={back}>К списку напоминаний</Link></p>
  </>
}

export function Reminders({id,team,owner,userId}:{userId:string,id:string,team:string,owner:boolean}){
  const [params,change]=useSearchParams()
  const location=useLocation()
  const creating=params.has('create')
  const detail=params.get('reminder')
  const query=params.get('search')??''
  const status=params.get('status')??''
  const number=Number(params.get('page'))
  const page=Number.isSafeInteger(number) && number>0 && number<=2147483647?number:1
  const base='/teams/'+id+'/reminders'
  const filters=new URLSearchParams({page:String(page),pageSize:'20'})
  if(status)filters.set('status',status)
  if(query.trim())filters.set('search',query.trim())
  const path=detail?base+'/'+(/^[a-f0-9-]+$/i.test(detail)?detail:'invalid'):base+'?'+filters
  const [result,set]=useState<{path:string,data?:Reminder|Page<Reminder>,error?:unknown}>()
  const [attempt,retry]=useState(0)
  useEffect(()=>{
    if(creating)return
    let stop=()=>{}
    const timer=setTimeout(()=>{
      stop=latest(signal=>request<Reminder|Page<Reminder>>(path,'GET',undefined,signal),
        data=>set({path,data}),error=>set({path,error}))
    },!detail && query?250:0)
    return ()=>{clearTimeout(timer);stop()}
  },[path,attempt,detail,query,creating])
  function link(key:string,value:string){
    const p=new URLSearchParams(params)
    if(key==='search'||key==='status')p.delete('page')
    if(value)p.set(key,value)
    else p.delete(key)
    return location.pathname+(p.size?'?'+p:'')
  }
  if(creating)return <CreateReminder userId={userId} id={id} owner={owner} back={link("create","")}/>
  const {error,data}=result?.path===path?result:{}
  const back=link('reminder','')
  if(error instanceof ApiError && error.status===401)return <Navigate replace to="/login" state={{from:location.pathname+location.search}}/>
  const unavailable=error instanceof ApiError && [400,403,404].includes(error.status)
  const pending=error?<State title={unavailable?'Напоминание или команда недоступны':'Не удалось загрузить данные'}
    retry={unavailable?undefined:()=>{set(undefined);retry(n=>n+1)}}/>:<State title="Загружаем…"/>
  if(detail)return data && 'title' in data?<Detail key={path} {...{id,owner,userId}} update={value=>set(current=>current?.path===path?{path,data:value}:current)} item={data} team={team} back={back}/>:<>{pending}<Link to={back}>К списку напоминаний</Link></>
  const list=data && 'items' in data?data:undefined
  const pages=Math.ceil((list?.totalCount??0)/20)
  return <>
    <div className="row"><div><h1>Напоминания</h1>Общее расписание команды «{team}».</div>
      <nav className="remTools"><Link to="/">Мои команды</Link><Link className="primary" to={link("create","1")}><img alt="" src="/588-1.svg"/>Создать напоминание</Link></nav></div>
    <div className="tabs">{[['','Все'],['Active','Активные'],['Paused','На паузе'],['Completed','Завершённые']].map(([key,text])=>
      <button key={key} aria-pressed={status===key} onClick={()=>change(link('status',key).split('?')[1]??'')}>{text}</button>)}</div>
    <label className="search">Поиск<input type="search" maxLength={200} value={query} placeholder="Найти напоминание"
      onChange={e=>change(link('search',e.target.value).split('?')[1]??'',{replace:true})}/><img alt="" src="/627-8.svg"/></label>
    {!list?pending:!list.items.length?<><State title={list.totalCount?'Страница пуста':query.trim()||status?'Ничего не найдено':'Напоминаний пока нет'}/>
      {(query||status||page>1)&&<Link to={base}>Показать все напоминания</Link>}</>:
      <table className="remList"><thead><tr><th>Название и расписание</th><th>Ближайшее срабатывание</th><th>Статус</th><th/></tr></thead>
        <tbody>{list.items.map(r=><tr key={r.id}>
          <td><Link to={link('reminder',r.id)}>{r.title}</Link><div>{repeat(r)} · {date(r.startLocalDate)}</div></td>
          <td>{next(r)}<div>{zone(r)}</div></td><td><Badge item={r}/></td>
          <td><Link to={link('reminder',r.id)}>Открыть</Link></td>
        </tr>)}</tbody></table>}
    {pages>1 && page<=pages && <nav className="remBar" aria-label="Страницы">
      {page>1?<Link to={link('page',String(page-1))}>Назад</Link>:<span/>}
      Страница {page} из {pages}
      {page<pages?<Link to={link('page',String(page+1))}>Далее</Link>:<span/>}</nav>}
    <p>Время каждого напоминания указано в его часовом поясе.</p>
  </>
}
