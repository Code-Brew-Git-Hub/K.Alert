import {chromium} from 'playwright-core'
import assert from 'node:assert/strict'
import {readFileSync} from 'node:fs'
const browser=await chromium.launch({channel:'chrome'})
try{
 const page=await browser.newPage({viewport:{width:1440,height:900}})
 page.setDefaultTimeout(6000)
 const base='https://localhost:5173'
 const api=base+'/api/v1'
 const text=t=>page.getByText(t,{exact:true}).first()
 const search=page.getByPlaceholder('Найти напоминание')
 const errors=[]
 page.on('pageerror',e=>errors.push(e.message))
 if(process.argv.includes('--local')){
   const csrf=(await (await page.request.get(api+'/auth/csrf')).json()).data.csrfToken
   const response=await page.request.post(api+'/auth/login',{headers:{'X-CSRF-Token':csrf},data:JSON.parse(readFileSync(0,'utf8'))})
   assert.equal(response.status(),200)
   await page.goto(base)
   await page.locator('.card').filter({hasText:'Проверка этапа 04'}).first().click()
   await text('Напоминаний пока нет').waitFor()
   await search.fill('проверка')
   await text('Активные').click()
   await text('Ничего не найдено').waitFor()
   await page.goto(page.url()+'&reminder=aaaaaaaa-aaaa-4aaa-aaaa-aaaaaaaaaaaa')
   await text('Напоминание или команда недоступны').waitFor()
   console.log('Docker empty, filters and missing reminder OK')
 }
 let role='Owner'
 const rows=Array.from({length:21},(_,i)=>({
   id:String(i+1),title:i===0?'Ротация сервисных секретов':i===19?'Я'.repeat(200):'Проверка '+(i+1),
   text:'Обновите сервисные секреты и проверьте доступы.\nПосле замены убедитесь, что сервисы работают.',
   status:['Active','Paused','Completed'][i%3],startLocalDate:'2026-11-25',localTime:'10:00:00',
   timeZoneId:'Asia/Yekaterinburg',nextOccurrenceAt:i%3===0?'2027-11-25T05:00:00Z':null,repeatUnit:'Year',repeatInterval:1
 }))
 await page.route('**/api/v1/**',async route=>{
   const url=new URL(route.request().url()), p=url.searchParams
   const ok=data=>route.fulfill({json:{data}})
   if(url.pathname.endsWith('/occurrences'))return ok({items:[],totalCount:0,page:1,pageSize:3})
   if(url.pathname.endsWith('/csrf'))return ok({csrfToken:'fixture'})
   if(url.pathname.endsWith('/me'))return ok({id:'qa',displayName:'Дмитрий'})
   if(url.pathname.endsWith('/teams/aaaa'))return ok({id:'aaaa',name:'Платформа',currentUserRole:role})
   if(url.pathname.endsWith('/reminders')){
     const page=Number(p.get('page')), q=p.get('search')||''
     assert.equal(p.get('pageSize'),'20')
     const filtered=rows.filter(r=>(!p.has('status')||r.status===p.get('status'))&&r.title.includes(q))
     return ok({items:filtered.slice((page-1)*20,page*20),page,pageSize:20,totalCount:filtered.length})
   }
   const item=rows.find(r=>url.pathname.endsWith('/reminders/'+r.id))
   return item?ok(item):route.fulfill({status:404,json:{code:'reminder_not_found'}})
 })
 await page.goto(base+'/teams/aaaa/reminders')
 await text('Далее').click()
 await text('Проверка 21').waitFor()
 assert.equal(await page.locator('tbody tr').count(),1)
 await text('Назад').click()
 await text(rows[19].title).waitFor()
 assert.equal(await page.locator('tbody tr').count(),20)
 assert(await page.evaluate(()=>document.body.scrollWidth<=innerWidth))
 await page.evaluate(()=>document.fonts.ready)
 await page.screenshot({path:'dist/qa06/list.png'})
 await text(rows[0].title).click()
 await text('Сообщение').waitFor()
 await page.reload()
 await text('Расписание').waitFor()
 assert.match(await page.locator('.remNext').innerText(),/10:00/)
 await page.screenshot({path:'dist/qa06/detail.png'})
 await text('К списку напоминаний').click()
 await text('Далее').click()
 await search.fill('Ротация')
 await search.fill('Проверка 21')
 await text('Завершённые').click()
 await text('Проверка 21').waitFor()
 assert(!page.url().includes('page=2'))
 await text('Активные').click()
 await text('Ничего не найдено').waitFor()
 role='Member'
 await text('Показать все напоминания').click()
 await page.reload()
 await text('Участник команды').waitFor()
 await text(rows[0].title).click()
 await text('Сообщение').waitFor()
 assert.deepEqual(errors,[])
 console.log('Chrome 21 reminders, long title, combined filters, reset, reload, time zone and both roles OK')
}finally{await browser.close()}
