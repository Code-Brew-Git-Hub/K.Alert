import {chromium} from 'playwright-core'
import assert from 'node:assert/strict'
import {readFileSync} from 'node:fs'
const credentials=JSON.parse(readFileSync(0,'utf8'))
const browser=await chromium.launch({channel:'chrome'})
try{
 const page=await browser.newPage({viewport:{width:1440,height:900}})
 page.setDefaultTimeout(6000)
 const base='https://localhost:5173',api=base+'/api/v1'
 const text=t=>page.getByText(t,{exact:true}).first()
 const input=name=>page.locator('[name="'+name+'"]')
 const login=async()=>{
   const csrf=(await (await page.request.get(api+'/auth/csrf')).json()).data.csrfToken
   const response=await page.request.post(api+'/auth/login',{headers:{'X-CSRF-Token':csrf},data:credentials})
   assert.equal(response.status(),200)
   await page.goto(base)
   await page.locator('.card').first().waitFor()
 }
 await login()
 const teams=await page.locator('.card').filter({hasText:'Проверка этапа 04'}).evaluateAll(nodes=>nodes.map(n=>n.href))
 assert(teams.length>=2)
 const open=async team=>{
   await page.goto(team)
   await text('Создать напоминание').click()
   await input('title').waitFor()
 }
 await open(teams[0])
 const data={title:'Проверка резервных копий',text:'Проверить копии\nЗаписать результат',startLocalDate:'2032-01-31',localTime:'15:00',timeZoneId:'Asia/Yekaterinburg',repeatUnit:'Day',repeatInterval:'1',endLocalDate:'2032-02-01'}
 for(const [k,v] of Object.entries(data)){
   if(['timeZoneId','repeatUnit'].includes(k))await input(k).selectOption(v)
   else await input(k).fill(v)
 }
 const verify=async()=>{
   await input('title').waitFor()
   for(const [k,v] of Object.entries(data))assert.equal(await input(k).inputValue(),v,k)
 }
 const dates=page.locator('.schedulePreview li')
 assert.equal(await dates.count(),2)
 await page.reload()
 await verify()
 await input('repeatUnit').selectOption('Week')
 data.repeatUnit='Week'
 assert.equal(await dates.count(),1)
 await page.screenshot({path:'dist/qa07/weekly.png'})
 await input('repeatInterval').fill('2')
 await input('endLocalDate').fill('2032-05-01')
 data.repeatInterval='2';data.endLocalDate='2032-05-01'
 assert.equal(await dates.count(),3)
 await text('Каждые 2 недели в 15:00').waitFor()
 await page.screenshot({path:'dist/qa07/draft.png'})
 const channels=await page.request.get(teams[0].replace(base,api).replace('/reminders','/channels'))
 assert.equal((await channels.json()).data.items.length,0)
 await page.locator('form .primary').click()
 await text('Откройте каналы в новой вкладке').waitFor()
 await page.reload()
 await verify()
 await text('Выйти').click()
 await page.waitForURL(base+'/login')
 await login()
 await open(teams[1])
 assert.equal(await input('title').inputValue(),'')
 await open(teams[0])
 await verify()
 await page.route(api+'/auth/me',route=>route.fulfill({json:{data:{id:'other',displayName:'Другой участник'}}}))
 await open(teams[0])
 assert.equal(await input('title').inputValue(),'')
 await page.unroute(api+'/auth/me')
 await open(teams[0])
 await verify()
 await text('Очистить форму').click()
 await text('Оставить').click()
 await verify()
 await text('Очистить форму').click()
 await text('Подтвердить очистку').click()
 await page.reload()
 assert.equal(await input('text').inputValue(),'')
 await input('title').fill('Пример')
 await input('text').fill('Тест')
 await input('startLocalDate').fill('2032-02-29')
 await input('localTime').fill('15:00')
 await page.route('**/reminders',r=>r.request().method()==='POST'?r.fulfill({status:201,json:{data:{id:'abcd'}}}):r.continue())
 await page.locator('form .primary').click()
 await page.waitForURL('**/*?reminder=abcd')
 await open(teams[0])
 assert.equal(await input('title').inputValue(),'')
 await text('Выйти').click()
 await page.waitForURL(base+'/login')
 console.log('Chrome F5, 409, real logout/login, two teams, simulated user, day/week, 3 dates, manual reset and mock 201 OK')
}finally{await browser.close()}
