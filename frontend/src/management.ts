import {ApiError} from './api'
import type {Reminder} from './Reminders'

export function isDeletedReminder(error:unknown){
  return error instanceof ApiError && error.status===409 && error.problem.code==='reminder_deleted'
}

export function managementError(e:unknown,owner:boolean){
  if(e instanceof ApiError){
    switch(e.problem.code){
      case 'version_conflict':return 'Напоминание уже изменили. Откройте актуальную версию.'
      case 'no_active_channels':return 'Нет активных каналов. '+(owner?'Включите канал доставки.':'Попросите владельца подключить канал.')
      case 'no_future_occurrences':return 'Будущих срабатываний нет. Измените расписание.'
      case 'invalid_reminder_state':return 'Статус изменился. Обновите карточку.'
      case 'csrf_validation_failed':return 'Сеанс защиты истёк. Проверьте карточку перед повтором.'
    }
    if(e.status===401)return 'Войдите снова в другой вкладке.'
    if(e.status===403||e.status===404)return 'Напоминание удалено или доступ закрыт.'
    if(e.status===400)return e.problem.message||'Проверьте поля и расписание.'
  }
  return 'Сервер не подтвердил операцию. Проверьте карточку перед повтором.'
}

export function asForm(r:Reminder){
  return {title:r.title,text:r.text,startLocalDate:r.startLocalDate,
    localTime:r.localTime.replace(/^(\d\d:\d\d):00$/,'$1'),timeZoneId:r.timeZoneId,
    repeatUnit:String(r.repeatUnit),repeatInterval:String(r.repeatInterval??1),endLocalDate:r.endLocalDate??''}
}

export function changes(r:Reminder,form:ReturnType<typeof asForm>){
  const before=asForm(r)
  const patch={...(form.title.trim()!==r.title?{title:form.title.trim()}:{}),
    ...(form.text!==r.text?{text:form.text}:{})}
  function schedule(f:typeof form){
    const repeat=f.repeatUnit!=='None'
    return {startLocalDate:f.startLocalDate,localTime:f.localTime.length===5?f.localTime+':00':f.localTime,
      timeZoneId:f.timeZoneId,repeatUnit:f.repeatUnit,repeatInterval:repeat?Number(f.repeatInterval):null,
      endLocalDate:repeat&&f.endLocalDate||null}
  }
  const next=schedule(form)
  return {patch:Object.keys(patch).length?patch:null,
    schedule:JSON.stringify(next)===JSON.stringify(schedule(before))?null:next}
}
