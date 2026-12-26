import {useState,type FormEvent} from 'react'
import {Link,useNavigate} from 'react-router'
import {ApiError,request} from './api'
import {Info} from './ChannelUI'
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

export function CreateReminder({id,owner,back,userId}:{id:string,owner:boolean,back:string,userId:string}){
  const navigate=useNavigate()
  const key='kalert:draft:v1:'+userId+':'+id
  const [initial]=useState(()=>restore(key))
  const [values,set]=useState(initial.form)
  const [status,notify]=useState(initial.status)
  const [resetting,confirmReset]=useState(false)
  const schedule=preview(values)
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
      try{
        localStorage.setItem(key,JSON.stringify(next))
        notify('Черновик сохранён в этом браузере')
      }catch{notify('Не удалось сохранить черновик. Не закрывайте вкладку.')}
      warn({...errors,[name]:'',form:'',...(name==='timeZoneId'||name==='startLocalDate'?{localTime:'',endLocalDate:''}:{})})
    }}
  }
  function error(key:string){return errors[key] && <span role="alert">{errors[key]}</span>}
  async function submit(event:FormEvent){
    event.preventDefault()
    if(busy)return
    const problems:Record<string,string>={}
    if(!title.trim()||title.trim().length>200)problems.title='Введите от 1 до 200 символов'
    if(!text.trim()||text.length>3800)problems.text='Введите текст до 3800 символов'
    if(!startLocalDate || startLocalDate.length!==10)problems.startLocalDate='Укажите дату начала'
    if(!localTime)problems.localTime='Укажите время'
    else if(!problems.startLocalDate){
      const first=firstInstant(startLocalDate,localTime,timeZoneId)
      if(!Number.isFinite(first)||first<=Date.now())problems.localTime='Выберите дату и время в будущем'
    }
    if(repeats && (!/^\d+$/.test(repeatInterval)||Number(repeatInterval)<1||Number(repeatInterval)>2147483647))
      problems.repeatInterval='Укажите целое число от 1 до 2147483647'
    if(repeats && endLocalDate && (endLocalDate.length!==10||endLocalDate<startLocalDate))problems.endLocalDate='Окончание не может быть раньше начала'
    warn(problems)
    if(Object.keys(problems).length)return
    wait(true);block(false)
    try{
      const data=await request<{id:string}>(path,'POST',{...values,title:title.trim(),localTime:localTime+':00',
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
  return <>
    <h1>Создать напоминание</h1>
    <form className="newReminder" onSubmit={submit} noValidate>
      <fieldset disabled={busy}>
        <section>
          <h2>Сообщение</h2>
          <label>Название<input {...field('title')} placeholder="Например, Проверить резервную копию"/>{error('title')}</label>
          <label>Текст сообщения<textarea {...field('text')} placeholder="Что нужно сделать?"/>{error('text')}</label>
          <div className="remHint">{text.length} из 3800 · Не указывайте пароли и ключи</div>
          <div className="draftLine"><span role="status">{status}</span>
            {resetting?<><button type="button" onClick={clearDraft}>Подтвердить очистку</button>
              <button type="button" onClick={()=>confirmReset(false)}>Оставить</button></>:
              <button type="button" onClick={()=>confirmReset(true)}>Очистить форму</button>}
          </div>
          <div className="schedulePreview" aria-live="polite">
            <strong>{schedule.hint}</strong>
            {schedule.dates.length>0 && <ol>{schedule.dates.map(date=><li key={date}>{date}</li>)}</ol>}
          </div>
        </section>
        <section>
          <h2>Расписание</h2>
          <div className="pair">
            <label>Дата начала<input type="date" {...field('startLocalDate')}/>{error('startLocalDate')}</label>
            <label>Время<input type="time" {...field('localTime')}/>{error('localTime')}</label>
          </div>
          <label>Часовой пояс<select {...field('timeZoneId')}>
            {[...new Set([Intl.DateTimeFormat().resolvedOptions().timeZone,...zones])].map(z=><option key={z} value={z}>{cities[z]||z}</option>)}
          </select>{error('timeZoneId')}</label>
          <div className="pair">
            <label>Повторение<select {...field('repeatUnit')}>{Object.entries(units).map(([v,t])=><option value={v} key={v}>{t}</option>)}</select>{error('repeatUnit')}</label>
            {repeats && <label>Интервал<input type="number" min="1" step="1" {...field('repeatInterval')}/>{error('repeatInterval')}</label>}
          </div>
          {summary && <div className="repeatSummary">{summary}{localTime && ' в '+localTime}</div>}
          {repeats && <label>Дата окончания включительно · необязательно<input type="date" {...field('endLocalDate')}/>{error('endLocalDate')}</label>}
          <p className="remHint">Время указано в выбранном часовом поясе. Ближайшее срабатывание рассчитает сервер.</p>
        </section>
      </fieldset>
      {blocked && <div role="alert"><Info title="Напоминание не создано. Нет активных каналов доставки.">
        Данные остались в этой форме. {owner?<><Link target="_blank" rel="noopener" to={'/teams/'+id+'/channels'}>Откройте каналы в новой вкладке</Link>, подключите или включите канал и вернитесь сюда.</>:'Попросите владельца команды подключить канал.'}
      </Info></div>}
      {error('form')}
      <div className="formActions"><button className="primary" disabled={busy}>{busy?'Создаём…':'Создать напоминание'}</button>
        <button type="button" disabled={busy} onClick={()=>navigate(back)}>Отмена</button></div>
    </form>
  </>
}

