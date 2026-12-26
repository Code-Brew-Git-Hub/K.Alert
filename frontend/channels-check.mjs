import {chromium} from 'playwright-core'
import assert from 'node:assert/strict'
import {join} from 'node:path'

const browser=await chromium.launch({channel:'chrome'})
try{
  const page=await browser.newPage({viewport:{width:1440,height:900}})
  page.setDefaultTimeout(5500)
  const errors=[]
  page.on('pageerror',e=>errors.push(e.message))
  const origin='https://localhost:5173'
  const team={name:'Платформа',currentUserRole:'Owner',id:'aaaa'}
  const link=origin+'/teams/aaaa/channels'
  let items=['Платформа','Дежурная смена','Архив проекта'].map((name,i)=>({name,id:String(i),type:'Telegram',isEnabled:i!==2}))
  let status='WaitingForChat', attempts=0, reads=0, starts=0
  let expiresAt=new Date(Date.now()+720000).toISOString()
  await page.route('**/api/v1/**',route=>{
    const req=route.request()
    const path=new URL(req.url()).pathname.split('/api/v1/')[1]
    const ok=data=>route.fulfill({json:{data}})
    if(path==='auth/csrf')return ok({csrfToken:'fixture'})
    if(path==='auth/me')return ok({id:'user',displayName:'Дмитрий'})
    if(path==='teams/aaaa')return ok(team)
    if(path.endsWith('/channels'))return ok({items})
    if(path.includes('/channels/')){
      const channel=items.find(c=>c.id===path.split('/').pop())
      if(req.method()==='PATCH')Object.assign(channel,req.postDataJSON())
      if(req.method()==='DELETE'){
        items=items.filter(c=>c!==channel)
        return route.fulfill({status:204})
      }
      return ok(channel)
    }
    if(path.endsWith('/confirm')){
      attempts++
      if(attempts===1)return route.fulfill({status:422,json:{code:'telegram_chat_unavailable'}})
      status='Completed'
      items.unshift({id:'new',name:'Новый чат',type:'Telegram',isEnabled:true})
      return ok({channelId:'new'})
    }
    if(path.endsWith('/telegram-chat-connection-requests')){
      starts++
      return ok({id:String(starts),status:'WaitingForChat',expiresAt,connectUrl:'https://t.me/fixture_bot?startgroup=fixture'})
    }
    if(path.includes('/telegram-chat-connection-requests/')){
      reads++
      return ok({id:String(starts),status,expiresAt,chatTitle:'Новый чат'})
    }
    errors.push(path)
    return route.abort()
  })
  const button=name=>page.getByRole('button',{name,exact:true})
  const click=name=>button(name).click()
  const shot=async name=>{
    if(process.env.CHANNEL_SHOTS)await page.screenshot({path:join(process.env.CHANNEL_SHOTS,name+'.png')})
  }
  const visible=text=>page.getByText(text).first().waitFor()
  const focus=()=>page.evaluate(()=>window.dispatchEvent(new Event('focus')))
  await page.goto(link)
  await visible('Архив проекта')
  await page.evaluate(()=>document.fonts.ready)
  await shot('list')
  await button('Настроить').nth(1).click()
  await page.locator('#channelName').waitFor()
  await shot('settings')
  await page.locator('#channelName').fill(' ')
  await click('Сохранить')
  await visible('Введите от 1 до 100 символов')
  await page.locator('#channelName').fill('  Смена  ')

  await page.locator('.setting input').press('Space')
  await click('Сохранить')
  await visible('Смена')
  assert.equal(items[1].isEnabled,false)
  await button('Настроить').nth(1).click()
  await page.locator('.setting input').press('Space')
  await click('Сохранить')
  await page.locator('dialog').waitFor({state:'detached'})
  assert.equal(items[1].isEnabled,true)
  await button('Настроить').nth(1).click()
  await click('Удалить канал')
  await page.mouse.move(1,1)
  assert.equal(await button('Удалить').evaluate(n=>getComputedStyle(n).backgroundColor),'rgb(201, 0, 34)')
  await button('Удалить').hover()
  assert.equal(await button('Удалить').evaluate(n=>getComputedStyle(n).backgroundColor),'rgb(170, 0, 29)')
  await shot('delete')
  await click('Отмена')
  await click('Удалить канал')
  await click('Удалить')
  await visible('Архив проекта')
  assert.equal(items.length,2)
  await click('Подключить Telegram-чат')
  await visible('Выбрать чат в Telegram')
  assert(await button('Проверить и подключить').isDisabled())
  await shot('waiting')
  status='WaitingForConfirmation'
  await focus()
  await visible('Выбран чат «Новый чат».')
  await shot('selected')
  await click('Проверить и подключить')
  await visible('Не удалось подключить чат')
  await shot('error')
  assert.equal(attempts,1)
  await click('Повторить проверку')
  await visible('Новый чат')
  await page.reload()
  await visible('Новый чат')
  assert.equal(attempts,2)
  status='Expired'
  await click('Подключить Telegram-чат')
  await visible('Срок ссылки истёк.')
  status='WaitingForChat'
  await click('Создать новую ссылку')
  await visible('Выбрать чат в Telegram')
  await click('Отмена')
  await visible('Новый чат')
  const count=reads
  await focus()
  team.currentUserRole='Member'
  await page.reload()
  await visible('Новый чат')
  assert.equal(await button('Настроить').count(),0)
  assert.equal(await button('Подключить Telegram-чат').count(),0)
  assert.equal(reads,count)
  assert.deepEqual(errors,[])
  console.log('Chrome 1440x900: channel settings, delete, confirmation, 422, retry, expiry, cancellation and Member OK')
}finally{await browser.close()}



