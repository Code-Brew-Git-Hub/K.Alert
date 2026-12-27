import {chromium} from 'playwright-core'
import assert from 'node:assert/strict'

import {firstInstant} from './src/schedule.ts'
const manual=process.argv.includes('--manual')
const browser=await chromium.launch({channel:'chrome',headless:!manual})
try{
 const context=await browser.newContext({viewport:{width:1440,height:900}})
 const url='https://localhost:5173/teams/aaaa/reminders?reminder=abc'
 let item={id:'abc',title:'Проверить резервную копию',text:'Проверьте журнал и сообщите о результате.',
   version:'9007199254740993',status:'Active',startLocalDate:'2025-11-25',localTime:'10:00:00',
   timeZoneId:'Asia/Yekaterinburg',nextOccurrenceAt:'2031-11-25T05:00:00Z',repeatUnit:'Year',repeatInterval:1,endLocalDate:null}
 let problem='',ownerTab
 const calls=[]
 await context.route('**/api/v1/**',async route=>{
   const req=route.request(),u=new URL(req.url()),p=u.pathname.split('/').pop()
   const ok=data=>route.fulfill({json:{data}})
   if(p==='occurrences')return ok({items:[],totalCount:0,page:1,pageSize:3})
   const fail=(code,status=409)=>route.fulfill({status,json:{code}})
   if(p==='csrf')return ok({csrfToken:'fixture'})
   const currentRole=req.frame().page()===ownerTab?'Owner':'Member'
   if(p==='me')return ok({id:currentRole,displayName:'Дмитрий'})
   if(p==='aaaa')return ok({id:'aaaa',name:manual?'Пример · без сервера':'Платформа',currentUserRole:currentRole})
   if(p==='reminders'&&req.method()!=='GET')return fail('no_active_channels')
   if(p==='reminders')return ok({items:item?[item]:[],totalCount:item?1:0})
   if(req.method()==='GET')return item?ok(item):fail('reminder_not_found',404)
   const {version,...fields}=req.postDataJSON()??Object.fromEntries(u.searchParams)
   calls.push([req.method(),p,version,fields])
   if(!item)return fail('reminder_not_found',404)
   if(version!==item.version)return fail('version_conflict')
   if(problem&&req.method()!=='PATCH')return fail(problem,problem==='forbidden'?403:problem==='server'?500:409)
   if(req.method()==='DELETE'){item=null;return route.fulfill({status:204})}
   item={...item,...fields,version:String(BigInt(version)+1n),status:p==='pause'?'Paused':p==='resume'?'Active':item.status}
   if(p==='schedule'&&item.status==='Completed')item.status='Active'
   if((p==='schedule'||p==='resume')&&item.status==='Active'){
     const first=firstInstant(item.startLocalDate,item.localTime,item.timeZoneId)
     item.nextOccurrenceAt=first>Date.now()?new Date(first).toISOString():'2031-11-25T05:00:00Z'
   }
   if(p==='pause')item.nextOccurrenceAt=null
   return ok(item)
 })
 const open=async()=>{
   const page=await context.newPage()
   ownerTab??=page
   page.setDefaultTimeout(4500)
   await page.goto(url)
   await page.getByText('Редактировать',{exact:true}).waitFor()
   return page
 }
 const a=await open()
 const draftUrl=url.split('?')[0]+'?create=1'
 await a.goto(draftUrl)
 const draft=a.locator('[name="title"]')
 await draft.fill('Отдельный черновик')
 await a.reload()
 await draft.waitFor()
 assert.equal(await draft.inputValue(),'Отдельный черновик')
 await a.goto(url)
 await a.getByText('Редактировать',{exact:true}).waitFor()
 const b=await open()
 if(manual){
   console.log('Две вкладки с примерами. Закройте браузер для завершения.')
   await new Promise(resolve=>browser.on('disconnected',resolve))
   process.exit(0)
 }
 const click=(page,name)=>page.getByRole('button',{name,exact:true}).click()
 const field=(page,name)=>page.locator('[name="'+name+'"]')
 const shot=async(page,name)=>{await page.evaluate(()=>document.fonts.ready);await page.screenshot({path:'dist/qa08/'+name+'.png',fullPage:true})}
 for(const page of [a,b])await click(page,'Редактировать')
 await field(a,'title').fill('Архив за неделю')
 await click(a,'Сохранить')
 await a.locator('h1').getByText('Архив за неделю').waitFor()
 assert.deepEqual(calls[0],['PATCH','abc','9007199254740993',{title:'Архив за неделю'}])
 await field(b,'text').fill('Моя проверка')
 await a.goto(draftUrl)
 await draft.waitFor()
 assert.equal(await draft.inputValue(),'Отдельный черновик')
 await a.getByText('Очистить форму').click()
 await a.getByText('Подтвердить очистку').click()
 await a.reload()
 await draft.waitFor()
 assert.equal(await draft.inputValue(),'')
 await shot(b,'edit')
 await click(b,'Сохранить')
 await b.getByRole('dialog').waitFor()
 await shot(b,'conflict')
 await b.getByRole('dialog').getByRole('button',{name:'Открыть актуальную версию'}).click()
 await b.locator('.editSide').getByText('Архив за неделю').waitFor()
 assert.equal(await field(b,'text').inputValue(),'Моя проверка')
 await click(b,'Заменить форму актуальной версией')
 await field(b,'text').fill('Моя проверка')
 await field(b,'startLocalDate').fill('2032-01-31')
 await field(b,'localTime').fill('15:00')
 await field(b,'timeZoneId').selectOption('Europe/Moscow')
 await field(b,'repeatUnit').selectOption('Week')
 await field(b,'repeatInterval').fill('2')
 await b.getByLabel('Указать дату окончания').check()
 await field(b,'endLocalDate').fill('2032-03-31')
 problem='no_active_channels'
 await click(b,'Сохранить')
 await b.getByText(/Изменения сообщения сохранены/).waitFor()
 assert.equal(item.text,'Моя проверка')
 assert.equal(calls.at(-1)[2],item.version)
 assert.equal(await field(b,'startLocalDate').inputValue(),'2032-01-31')
 await shot(b,'partial')
 problem=''
 await click(b,'Сохранить')
 await b.getByText('Редактировать',{exact:true}).waitFor()
 assert.deepEqual(calls.map(c=>c[0]),['PATCH','PATCH','PATCH','PUT','PUT'])
 assert.deepEqual(calls.at(-1)[3],{startLocalDate:'2032-01-31',localTime:'15:00:00',timeZoneId:'Europe/Moscow',repeatUnit:'Week',repeatInterval:2,endLocalDate:'2032-03-31'})
 await click(b,'На паузу')
 await b.getByText(/31 января 2032.*15:00/).first().waitFor()
 await shot(b,'pause')
 await click(b,'Приостановить')
 await b.getByText('Возобновить',{exact:true}).waitFor()
 for(const [code,msg] of [['no_future_occurrences','Будущих'],['no_active_channels','Нет активных'],['forbidden','доступ закрыт'],['server','не подтвердил'],['','']]){
   problem=code
   await click(b,'Возобновить')
   await b.getByRole('dialog').getByText('Возобновить',{exact:true}).click()
   await b.getByRole('dialog').waitFor({state:'hidden'})
   if(msg)assert.match(await b.getByRole('alert').innerText(),new RegExp(msg))
 }
 assert.equal(item.status,'Active')
 item.status='Completed'
 await b.reload()
 await b.getByText('Завершено',{exact:true}).waitFor()
 assert.equal(await b.getByRole('button',{name:/На паузу|Возобновить/}).count(),0)
 await click(b,'Редактировать')
 await field(b,'repeatUnit').selectOption('None')
 await click(b,'Сохранить')
 await b.getByText('Активно',{exact:true}).waitFor()
 assert.equal(calls.at(-1)[0],'PUT')
 assert.equal(item.endLocalDate,null)
 assert.equal(item.repeatInterval,null)
 await click(b,'Удалить напоминание')
 await click(b,'Отмена')
 await click(b,'Удалить напоминание')
 item.version=String(BigInt(item.version)+1n)
 await click(b,'Удалить')
 await b.getByText(/уже изменили/).waitFor()
 await click(b,'Обновить карточку')
 await b.getByText('Активно',{exact:true}).waitFor()
 assert(item)
 await click(b,'Удалить напоминание')
 await shot(b,'delete')
 await click(b,'Удалить')
 await b.getByText('Напоминаний пока нет').waitFor()
 assert.equal(item,null)
 console.log('Chrome OK: Owner, Member, conflict, PATCH + PUT, retry, pause/resume, errors, Completed, DELETE')
}finally{await browser.close()}
