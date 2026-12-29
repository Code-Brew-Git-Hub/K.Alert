import {useState,type FormEvent} from 'react'
import {Link,useNavigate} from 'react-router'
import {ApiError,request} from './api'
import type {Reminder} from './Reminders'
import {asForm,changes,isDeletedReminder,managementError} from './management'
import {Dialog,Info} from './ChannelUI'
import './createReminder.css'

const units={None:'Не повторять',Day:'Дни',Week:'Недели',Month:'Месяцы',Year:'Годы'}
const cities:Record<string,string>={'Asia/Yekaterinburg':'Екатеринбург','Europe/Moscow':'Москва','Asia/Novosibirsk':'Новосибирск','Asia/Vladivostok':'Владивосток'}
const zones=[...new Set([...Object.keys(cities),'UTC',...Intl.supportedValuesOf('timeZone')])]

import {firstInstant,frequency,preview} from './schedule'

const blank={title:'',text:'',startLocalDate:'',localTime:'',timeZoneId:Intl.DateTimeFormat().resolvedOptions().timeZone,
  repeatUnit:'None',repeatInterval:'1',endLocalDate:''}
function restore(key:string){
  try{
    const raw=localStorage.getItem(key)
    if(!raw)return {form:blank,status:'Черновик сохраняется только в этом браузере'}
    const saved=JSON.parse(raw)
    const form={...blank}
    for(const k of Object.keys(blank) as (keyof typeof blank)[]){
      if(typeof saved[k]!=='string')throw Error()
      form[k]=saved[k]
    }
    if(!Object.hasOwn(units,form.repeatUnit)||![blank.timeZoneId,...zones].includes(form.timeZoneId))throw Error()
    return {form,status:'Черновик восстановлен в этом браузере'}
  }catch{return {form:blank,status:'Не удалось восстановить черновик'}}
}

export function CreateReminder({id,owner,back,userId,edit}:{edit?:{item:Reminder,finish:(r:Reminder)=>void},id:string,owner:boolean,back:string,userId:string}){
  const navigate=useNavigate()
  const key='kalert:draft:v1:'+userId+':'+id
  const [initial]=useState(()=>edit?{form:asForm(edit.item),status:''}:restore(key))
  const [values,set]=useState(initial.form)
  const [status,notify]=useState(initial.status)
  const [showEnd,toggleEnd]=useState(!!initial.form.endLocalDate)
  const [resetting,confirmReset]=useState(false)
  const [base,setBase]=useState(edit?.item)
  const [deleted,setDeleted]=useState(false)
  const [conflict,showConflict]=useState(false)
  const [stale,markStale]=useState(false)
  const [fresh,compare]=useState<Reminder>()
  const [partial,report]=useState(false)
  const delta=base&&changes(base,values)
  const schedule=base&&!delta?.schedule?null:preview(values)
  const summary=frequency(values.repeatUnit,Number(values.repeatInterval))
  function clearDraft(){
    try{
      if(localStorage.getItem(key)===JSON.stringify(values))localStorage.removeItem(key)
      set(blank);warn({});block(false);confirmReset(false);notify('Форма очищена')
    }catch{notify('Не удалось очистить черновик')}
  }
  const [errors,warn]=useState<Record<string,string>>({})
  const [busy,wait]=useState(false)
  const [blocked,block]=useState(false)
  const {title,text,startLocalDate,localTime,timeZoneId,repeatUnit,repeatInterval,endLocalDate}=values
  const repeats=repeatUnit!=='None'
  const path='/teams/'+id+'/reminders'
  function field(name:keyof typeof values){
    return {name,value:values[name],'aria-invalid':!!errors[name],onChange:(e:{target:{value:string}})=>{
      const next={...values,[name]:e.target.value}
      set(next);confirmReset(false)
      if(!edit){
        try{
          localStorage.setItem(key,JSON.stringify(next))
          notify('Черновик сохранён в этом браузере')
        }catch{notify('Не удалось сохранить черновик. Не закрывайте вкладку.')}
      }
      warn({...errors,[name]:'',form:'',...(name==='timeZoneId'||name==='startLocalDate'?{localTime:'',endLocalDate:''}:{})})
    }}
  }
  function error(key:string){return errors[key] && <span role="alert">{errors[key]}</span>}
  async function reload(){
    if(!base||busy)return
    wait(true)
    try{
      compare(await request<Reminder>(path+'/'+base.id))
      warn({})
    }catch(e){
      if(isDeletedReminder(e))setDeleted(true)
      else warn({form:managementError(e,owner)})
    }
    finally{wait(false);showConflict(false)}
  }
  async function saveEdit(){
    if(!base||!edit||!delta||stale)return
    const url=path+'/'+base.id
    let current=base
    wait(true);block(false)
    try{
      if(delta.patch){
        current=await request<Reminder>(url,'PATCH',{version:base.version,...delta.patch})
        setBase(current)
        if(delta.schedule)report(true)
      }
      if(delta.schedule)current=await request<Reminder>(url+'/schedule','PUT',{version:current.version,...delta.schedule})
      edit.finish(current)
    }catch(e){
      if(isDeletedReminder(e))setDeleted(true)
      else if(e instanceof ApiError&&e.problem.code==='version_conflict'){
        markStale(true);showConflict(true)
      }else if(e instanceof ApiError&&e.problem.code==='no_active_channels')block(true)
      else warn({...Object.fromEntries(Object.entries(e instanceof ApiError?e.problem.errors??{}:{}).map(([k,v])=>[k,v.join(' ')])),form:managementError(e,owner)})
    }finally{wait(false)}
  }
  async function submit(event:FormEvent){
    event.preventDefault()
    if(busy)return
    const problems:Record<string,string>={}
    if(!title.trim()||title.trim().length>200)problems.title='Введите от 1 до 200 символов'
    if(!text.trim()||text.length>3800)problems.text='Введите текст до 3800 символов'
    if(!edit||delta?.schedule){
      if(!startLocalDate || startLocalDate.length!==10)problems.startLocalDate='Укажите дату начала'
      if(!localTime)problems.localTime='Укажите время'
      else if(!problems.startLocalDate){
        const first=firstInstant(startLocalDate,localTime,timeZoneId)
        if(!Number.isFinite(first)||first<=Date.now())problems.localTime='Выберите дату и время в будущем'
      }
      if(repeats && (!/^\d+$/.test(repeatInterval)||Number(repeatInterval)<1||Number(repeatInterval)>2147483647))
        problems.repeatInterval='Укажите целое число от 1 до 2147483647'
      if(repeats && endLocalDate && (endLocalDate.length!==10||endLocalDate<startLocalDate))problems.endLocalDate='Окончание не может быть раньше начала'
    }
    warn(problems)
    if(Object.keys(problems).length)return
    if(edit)return saveEdit()
    wait(true);block(false)
    try{
      const data=await request<{id:string}>(path,'POST',{...values,title:title.trim(),localTime:localTime.length===5?localTime+':00':localTime,
        repeatInterval:repeats?Number(repeatInterval):null,endLocalDate:repeats && endLocalDate || null})
      clearDraft()
      navigate(path+'?reminder='+encodeURIComponent(data.id),{replace:true})
    }catch(e){
      if(e instanceof ApiError && e.status===401)navigate('/login',{replace:true,state:{from:path+'?create=1'}})
      else if(e instanceof ApiError && e.problem.code==='no_active_channels')block(true)
      else if(e instanceof ApiError && e.status===400){
        const fields=Object.entries(e.problem.errors??{}).map(([k,v])=>[k,v.join(' ')])
        warn({...Object.fromEntries(fields),form:'Проверьте поля и расписание.'})
      }else warn({form:e instanceof ApiError && e.status===404?'Команда недоступна.':'Не удалось подтвердить создание. Проверьте список перед повторной отправкой.'})
    }finally{wait(false)}
  }
  const previewBox=schedule && <div className="schedulePreview" aria-live="polite">
            <strong>{schedule.hint}</strong>
            {schedule.dates.length>0 && <ol>{schedule.dates.map(date=><li key={date}>{date}</li>)}</ol>}
          </div>
  if(deleted)return <>
    <h1>Напоминание уже удалено</h1>
    <div role="alert" className="versionWarning">
      Другой участник команды удалил это напоминание. Сохранить изменения невозможно.<br/>
      Перед выходом скопируйте нужные данные, если хотите создать новое напоминание.
    </div>
    <div className="newReminder">
      <section>
        <label>Название<input readOnly value={title}/></label>
        <label>Текст сообщения<textarea readOnly value={text}/></label>
        <h2>Введённое расписание</h2>
        <p>{startLocalDate} в {localTime} · {cities[timeZoneId]||timeZoneId}</p>
        <p>{summary}{endLocalDate && ' · до '+endLocalDate}</p>
      </section>
      <div className="formActions"><Link to={back} replace>Вернуться к списку напоминаний</Link></div>
    </div>
  </>
  return <>
    <h1>{edit?'Редактировать напоминание':'Создать напоминание'}</h1>
    {edit && <div className="remHint">Сообщение получат все активные чаты команды.</div>}
    {conflict && <Dialog title="Напоминание уже изменили" busy={busy} close={()=>showConflict(false)}>
      <p>Другой участник сохранил новую версию.<br/>Откройте её и сравните со своими изменениями.</p>
      <button className="primary" disabled={busy} onClick={reload}>Открыть актуальную версию</button>
    </Dialog>}
    <div className={edit?'editLayout':undefined}>
    <form className="newReminder" onSubmit={submit} noValidate>
      <fieldset disabled={busy}>
        <section>
          {!edit && <h2>Сообщение</h2>}
          <label>Название<input {...field('title')} placeholder="Например, Проверить резервную копию"/>{error('title')}</label>
          {edit && <div className="remHint">{title.length} / 200</div>}
          <label>Текст сообщения<textarea {...field('text')} placeholder="Что нужно сделать?"/>{error('text')}</label>
          <div className="remHint">{text.length} из 3800 · Не указывайте пароли и ключи</div>
          {!edit && <div className="draftLine"><span role="status">{status}</span>
            {resetting?<><button type="button" onClick={clearDraft}>Подтвердить очистку</button>
              <button type="button" onClick={()=>confirmReset(false)}>Оставить</button></>:
              <button type="button" onClick={()=>confirmReset(true)}>Очистить форму</button>}
          </div>}
          {!edit && schedule && previewBox}
        </section>
        <section>
          <h2>Расписание</h2>
          <div className="pair">
            <label>Дата начала<input type="date" {...field('startLocalDate')}/>{error('startLocalDate')}</label>
            <label>Время<input type="time" step={localTime.length>5?1:60} {...field('localTime')}/>{error('localTime')}</label>
          </div>
          <label>Часовой пояс<select {...field('timeZoneId')}>
            {[...new Set([Intl.DateTimeFormat().resolvedOptions().timeZone,...zones,timeZoneId])].map(z=><option key={z} value={z}>{edit&&cities[z]?cities[z]+' · '+z:cities[z]||z}</option>)}
          </select>{error('timeZoneId')}</label>
          <div className="pair">
            <label>Повторение<select {...field('repeatUnit')}>{Object.entries(units).map(([v,t])=><option value={v} key={v}>{t}</option>)}</select>{error('repeatUnit')}</label>
            {repeats && <label>Интервал<input type="number" min="1" step="1" {...field('repeatInterval')}/>{error('repeatInterval')}</label>}
          </div>
          {!edit && summary && <div className="repeatSummary">{summary}{localTime && ' в '+localTime}</div>}
          {repeats && edit && <label className="endToggle"><input type="checkbox" checked={showEnd} onChange={event=>{
            toggleEnd(event.target.checked)
            if(!event.target.checked)set({...values,endLocalDate:''})
          }}/>Указать дату окончания</label>}
          {repeats && (!edit||showEnd) && <label>Дата окончания включительно · необязательно<input type="date" {...field('endLocalDate')}/>{error('endLocalDate')}</label>}
          {!edit && <p className="remHint">Время указано в выбранном часовом поясе. Ближайшее срабатывание рассчитает сервер.</p>}
        </section>
      </fieldset>
      {blocked && <div role="alert"><Info title={edit?"Расписание не сохранено. Нет активных каналов доставки.":"Напоминание не создано. Нет активных каналов доставки."}>
        Данные остались в этой форме. {owner?<><Link target="_blank" rel="noopener" to={'/teams/'+id+'/channels'}>Откройте каналы в новой вкладке</Link>, подключите или включите канал и вернитесь сюда.</>:'Попросите владельца команды подключить канал.'}
      </Info></div>}
      {partial && <p role="status">Изменения сообщения сохранены. Новое расписание пока не подтверждено.</p>}
      {error('form')}
      <div className="formActions"><button className="primary" disabled={busy||stale||!!edit&&!delta?.patch&&!delta?.schedule}>{edit?(busy?'Сохраняем…':'Сохранить'):(busy?'Создаём…':'Создать напоминание')}</button>
        <button type="button" disabled={busy} onClick={()=>edit&&base?edit.finish(fresh??base):navigate(back)}>Отмена</button></div>
    </form>
    {edit && base && <div className="editSide">
      <section><h2>Ближайшее срабатывание</h2>
        {schedule?previewBox:<strong>{base.nextOccurrenceAt?new Date(base.nextOccurrenceAt).toLocaleString('ru',{timeZone:base.timeZoneId,day:'numeric',month:'long',year:'numeric',hour:'2-digit',minute:'2-digit'}):'Не запланировано'}</strong>}
        <p>{cities[timeZoneId]||timeZoneId}</p>
        {summary && <p>{summary}{localTime && ' в '+localTime}</p>}
        {base.status==='Paused' && <p>Напоминание останется на паузе.</p>}
        {base.status==='Completed' && <p>Новое расписание снова включит напоминание.</p>}
      </section>
      {stale && <div className="versionWarning">Данные изменились.<br/><button disabled={busy} onClick={reload}>Открыть актуальную версию</button></div>}
      {fresh && <section><h2>Актуальная версия</h2><strong>{fresh.title}</strong>
        <p className="remText">{fresh.text}</p>
        <p>{fresh.startLocalDate} · {fresh.localTime} · {fresh.timeZoneId}</p>
        <p>{frequency(fresh.repeatUnit,fresh.repeatInterval??1)} {fresh.endLocalDate && 'до '+fresh.endLocalDate}</p>
        <p>Ваш ввод остался слева. Скопируйте нужные правки перед заменой формы.</p>
        <button disabled={busy} onClick={()=>{
          setBase(fresh);set(asForm(fresh));toggleEnd(!!fresh.endLocalDate);compare(undefined);markStale(false);report(false);warn({});block(false)
        }}>Заменить форму актуальной версией</button>
      </section>}
    </div>}
    </div>
  </>
}
