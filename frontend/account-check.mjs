import {chromium} from 'playwright-core'
import {readFileSync} from 'node:fs'
import assert from 'node:assert/strict'
const credentials=JSON.parse(readFileSync(0,'utf8'))
const browser=await chromium.launch({channel:'chrome'})
try{
 const page=await browser.newPage({viewport:{width:1440,height:900}})
 const origin='https://localhost:5173'
 const api=origin+'/api/v1/auth/'
 page.setDefaultTimeout(6000)
 await page.goto(origin+'/login')
 await page.getByRole('button',{name:'Войти'}).click()
 await page.getByRole('alert').first().waitFor()
 await page.getByText('Зарегистрироваться').click()
 await page.locator('#repeat').waitFor()
 await page.getByRole('button',{name:'Зарегистрироваться'}).click()
 assert.equal(await page.locator('[role=alert]').count(),3)
 const call=async(action,data)=>{
   const csrf=await page.request.get(api+'csrf')
   const response=await page.request.post(api+action,{data,headers:{'X-CSRF-Token':(await csrf.json()).data.csrfToken}})
   const status=response.status()
   const code=status>=400?(await response.json()).code:'ok'
   console.log(action,status,code)
   return [status,code]
 }
 const registration={...credentials,displayName:'Проверка K.Alert'}
 const [first]=await call('register',registration)
 if(first===201){
   await page.goto(origin)
   await page.getByText(registration.displayName).waitFor()
   await page.getByText('Выйти',{exact:true}).click()
   await page.waitForURL(origin+'/login')
 }
 assert.deepEqual(await call('register',registration),[409,'email_already_exists'])
 assert.deepEqual(await call('login',{...credentials,password:credentials.password+'x'}),[401,'invalid_credentials'])
 assert.equal((await call('login',credentials))[0],200)
 await page.goto(origin)
 await page.getByText(registration.displayName).waitFor()
 await page.reload()
 await page.getByText(registration.displayName).waitFor()
 if(process.argv.includes('--teams')){
   const create=page.getByRole('button',{name:'Создать команду'})
   await create.waitFor()
   const name='Проверка этапа 04'
   if(!await page.locator('.card').filter({hasText:name}).count()){
     await create.click()
     await page.locator('#teamName').fill('   ')
     await page.getByText('Создать',{exact:true}).click()
     await page.getByText('Введите название команды').waitFor()
     await page.locator('#teamName').fill(name)
     await page.getByText('Создать',{exact:true}).click()
   }else await page.locator('.card').filter({hasText:name}).first().click()
   await page.getByText('Владелец команды').waitFor()
   await page.reload()
   await page.getByText('Владелец команды').waitFor()
   for(const section of ['История доставок','Каналы доставки','Участники','Напоминания']){
     await page.getByRole('link',{name:section}).click()
     await page.getByRole('heading',{name:section}).waitFor()
     if(section==='Каналы доставки' && process.argv.includes('--channels')){
       await page.getByText('Пока нет подключённых чатов').waitFor()
       const statuses=[]
       page.on('response',r=>{
         if(r.url().includes('/telegram-chat-connection-requests'))statuses.push(r.status())
       })
       await page.getByRole('button',{name:'Подключить Telegram-чат'}).click()
       await page.getByText(/В локальном Docker/).waitFor()
       assert.equal(await page.locator('a[href*="t.me/"]').count(),0)
       await page.waitForLoadState('networkidle')
       assert.deepEqual(statuses.slice(0,2),[201,200])
       await page.getByRole('button',{name:'Отмена'}).click()
       await page.getByText('Пока нет подключённых чатов').waitFor()
       console.log('Docker empty channels, request 201, status 200, no Telegram navigation')
     }
   }
   await page.getByText('Мои команды',{exact:true}).click()
   await page.getByText(name,{exact:true}).first().waitFor()
   await page.goto(origin+'/teams/aaaaaaaa-aaaa-4aaa-aaaa-aaaaaaaaaaaa/reminders')
   await page.getByText('Команда недоступна').waitFor()
   await page.goto(origin)
   await create.waitFor()
   await create.click()
   const input=page.locator('#teamName')
   const submit=page.getByRole('button',{name:'Создать',exact:true})
   await input.fill('я'.repeat(101))
   await submit.click()
   await page.getByText('Не больше 100 символов').waitFor()
   await page.keyboard.press('Escape')
   const twins=page.locator('.card').filter({hasText:name})
   if(await twins.count()===1){
     await create.click()
     await input.fill('  '+name+'  ')
     await submit.click()
     await page.getByText('Владелец команды').waitFor()
     await page.goto(origin)
   }
   await page.reload()
   await twins.nth(1).waitFor()
   const links=await twins.evaluateAll(cards=>cards.map(c=>c.href))
   assert.equal(new Set(links).size,links.length)
   for(const link of links.slice(0,2)){
     await page.goto(link)
     await page.getByText('Владелец команды').waitFor()
     await page.reload()
     await page.getByText('Владелец команды').waitFor()
     assert.equal(page.url(),link)
   }
   console.log('Same name, different IDs, refresh OK')
   const teamsUrl=origin+'/api/v1/teams'
   await page.route(teamsUrl,r=>r.fulfill({json:{data:{items:[]}}}),{times:1})
   await page.goto(origin)
   await page.getByText('Начните со своей команды').waitFor()
   await create.click()
   await input.fill('я'.repeat(100))
   await page.route(teamsUrl,r=>r.fulfill({status:201,json:{data:{id:links[0].split('/')[4]}}}),{times:1})
   await submit.click()
   await page.getByText('Владелец команды').waitFor()
   await page.route(teamsUrl+'/*',r=>r.fulfill({status:403,json:{code:'forbidden'}}),{times:1})
   await page.goto(links[1])
   await page.getByText('Команда недоступна').waitFor()
   console.log('Mock empty list, 100 characters and 403 OK')
   const fixtures=links.slice(0,2).map((href,i)=>({id:href.split('/')[4],name:i?'Вторая':'Первая',currentUserRole:i?'Member':'Owner'}))
   await page.route(teamsUrl,r=>r.fulfill({json:{data:{items:fixtures}}}))
   await page.route(teamsUrl+'/*',r=>r.fulfill({json:{data:fixtures.find(t=>r.request().url().endsWith(t.id))}}))
   await page.goto(origin)
   for(const t of fixtures){
     await page.getByText(t.name,{exact:true}).click()
     await page.getByText(t.currentUserRole==='Owner'?'Владелец команды':'Участник команды').waitFor()
     await page.getByText('Мои команды',{exact:true}).click()
   }
   await page.getByText('Первая',{exact:true}).waitFor()
   await page.route(api+'me',r=>r.fulfill({json:{data:{id:'another-user',displayName:'Другой пользователь'}}}),{times:1})
   await page.route(teamsUrl,r=>r.fulfill({json:{data:{items:[]}}}),{times:1})
   await page.evaluate(()=>window.dispatchEvent(new Event('focus')))
   await page.getByText('Начните со своей команды').waitFor()
   assert.equal(await page.locator('.card').count(),0)
   console.log('Mock roles and account change OK')
 }
 await page.getByText('Выйти',{exact:true}).click()
 await page.waitForURL(origin+'/login')
 assert.equal((await page.request.get(api+'me')).status(),401)
 console.log('Chrome account OK')
}finally{await browser.close()}





