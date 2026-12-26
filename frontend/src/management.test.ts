import {describe,expect,it} from 'vitest'
import {asForm,changes} from './management'
import type {Reminder} from './Reminders'

const item:Reminder={
  id:'abc',title:'Проверка',text:'Исходный текст',status:'Paused',version:'9007199254740993',
  startLocalDate:'2025-11-25',endLocalDate:null,localTime:'10:00:00',timeZoneId:'Asia/Yekaterinburg',
  repeatUnit:'Week',repeatInterval:2,nextOccurrenceAt:null
}

describe('Изменения напоминания',()=>{
  it('не отправляет лишние поля при правке текста',()=>{
    expect(changes(item,{...asForm(item),text:' Новая\nстрока '}))
      .toEqual({patch:{text:' Новая\nстрока '},schedule:null})
  })
  it('отличает секунды и оставляет дату окончания пустой у разовой записи',()=>{
    const r={...item,localTime:'10:00:32'}
    expect(changes(r,asForm(r))).toEqual({patch:null,schedule:null})
    const delta=changes(r,{...asForm(r),repeatUnit:'None',endLocalDate:'2032-12-01'})
    expect(delta.schedule).toMatchObject({repeatInterval:null,endLocalDate:null,localTime:'10:00:32'})
  })
  it('игнорирует пробелы по краям названия и равнозначный интервал',()=>{
    expect(changes(item,{...asForm(item),title:' Проверка ',repeatInterval:'02'}))
      .toEqual({patch:null,schedule:null})
  })
})
