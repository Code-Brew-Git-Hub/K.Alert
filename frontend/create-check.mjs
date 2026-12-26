import {chromium} from 'playwright-core'
import assert from 'node:assert/strict'
import {readFileSync} from 'node:fs'
const browser=await chromium.launch({channel:'chrome'})
try{
 const page=await browser.newPage({viewport:{width:1440,height:900}})
 page.setDefaultTimeout(5000)
 const base='https://localhost:5173',api=base+'/api/v1'
 const text=t=>page.getByText(t,{exact:true}).first()
 const input=name=>page.locator('[name="'+name+'"]')
 const submit=()=>page.locator('form .primary').click()
 const start=async()=>{
   await text('Создать напоминание').click()
   await input('title').fill(' Проверить копию ')
   await input('text').fill('Строка 1\nСтрока 2')
   await input('startLocalDate').fill('2032-01-31')
   await input('localTime').fill('10:00')
   await input('timeZoneId').selectOption('Asia/Yekaterinburg')
 }
 if(process.argv.includes('--local')){
   const csrf=(await (await page.request.get(api+'/auth/csrf')).json()).data.csrfToken
   const response=await page.request.post(api+'/auth/login',{headers:{'X-CSRF-Token':csrf},data:JSON.parse(readFileSync(0,'utf8'))})
   assert.equal(response.status(),200)
   await page.goto(base)
   await page.locator('.card').filter({hasText:'Проверка этапа 04'}).first().click()
   await text('Напоминаний пока нет').waitFor()
   const channels=await page.request.get(page.url().replace(base,api).replace('/reminders','/channels'))
   assert.equal((await channels.json()).data.items.length,0)
   await start()
   await input('startLocalDate').fill('2020-01-01')
   await submit()
   await text('Выберите дату и время в будущем').waitFor()
   await input('startLocalDate').fill('2032-01-31')
   const post=page.waitForResponse(r=>r.request().method()==='POST'&&r.url().endsWith('/reminders'))
   await submit()
   assert.equal((await post).status(),409)
   const popup=page.waitForEvent('popup')
   await text('Откройте каналы в новой вкладке').click()
   const tab=await popup
   await tab.getByText('Пока нет подключённых чатов').waitFor()
   await tab.close()
   assert.equal(await input('text').inputValue(),'Строка 1\nСтрока 2')
   console.log('Docker 409, owner return, retained text OK')
 }
 let saved,blocked=true
 await page.route('**/api/v1/**',r=>{
   const req=r.request(),url=new URL(req.url()).pathname
   const ok=data=>r.fulfill({json:{data}})
   if(url.endsWith('/csrf'))return ok({csrfToken:'fixture'})
   if(url.endsWith('/me'))return ok({id:'qa',displayName:'Дмитрий'})
   if(url.endsWith('/teams/aaaa'))return ok({id:'aaaa',name:'Платформа',currentUserRole:'Member'})
   if(req.method()==='POST'){
     saved=req.postDataJSON()
     if(blocked)return r.fulfill({status:409,json:{code:'no_active_channels'}})
     return r.fulfill({status:201,json:{data:{id:'abcd'}}})
   }
   if(url.endsWith('/abcd'))return ok({...saved,id:'abcd',status:'Active',nextOccurrenceAt:'2032-01-31T05:00:00Z'})
   return ok({items:[],totalCount:0})
 })
 const link=base+'/teams/aaaa/reminders'
 await page.goto(link)
 await start()
 await submit()
 await page.getByText(/Попросите владельца/).waitFor()
 assert.equal(saved.repeatInterval,null)
 assert.equal(saved.localTime,'10:00:00')
 assert.equal(saved.title,'Проверить копию')
 await input('repeatUnit').selectOption('Week')
 await input('repeatInterval').fill('2')
 await input('endLocalDate').fill('2031-12-01')
 await submit()
 await text('Окончание не может быть раньше начала').waitFor()
 await input('endLocalDate').fill('2032-05-01')
 await submit()
 await page.getByText(/Попросите владельца/).waitFor()
 assert.equal(saved.repeatInterval,2)
 await page.screenshot({path:'dist/qa07/form.png'})
 blocked=false
 for(const unit of ['Week','Month','Year','Day','None']){
   if(unit!=='Week'){await page.goto(link);await start()}
   await input('repeatUnit').selectOption(unit)
   if(unit==='Year')await input('startLocalDate').fill('2032-02-29')
   if(unit==='Day')await input('timeZoneId').selectOption('Europe/Moscow')
   await submit()
   await page.locator('.remNext').waitFor()
   assert.equal(saved.repeatUnit,unit)
   if(unit==='Year')assert.equal(saved.startLocalDate,'2032-02-29')
   if(unit==='Day')assert.equal(saved.timeZoneId,'Europe/Moscow')
 }
 console.log('Member, intervals, end date, Jan 31, Feb 29, time zone, all repeat types, 201 and detail OK')
}finally{await browser.close()}
