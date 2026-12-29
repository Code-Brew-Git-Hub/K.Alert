import {chromium} from 'playwright-core'
import assert from 'node:assert/strict'
import {join} from 'node:path'

const browser=await chromium.launch({channel:'chrome'})
const base='https://localhost:5173/teams/aaaa'
const team={id:'aaaa',name:'Платформа',currentUserRole:'Owner'}
const channel={id:'123',name:'Дежурная смена',type:'Telegram',isEnabled:true}
const reminder={
  id:'abc',title:'Проверить резервную копию',text:'Исходный текст',version:'1',
  status:'Active',startLocalDate:'2032-01-31',localTime:'10:00:00',
  timeZoneId:'Asia/Yekaterinburg',nextOccurrenceAt:'2032-01-31T05:00:00Z',
  repeatUnit:null,repeatInterval:null,endLocalDate:null
}

async function check(scenario){
  const page=await browser.newPage({viewport:{width:1440,height:900}})
  page.setDefaultTimeout(6000)
  const errors=[]
  page.on('pageerror',error=>errors.push(error.message))
  const button=name=>page.getByRole('button',{name,exact:true})
  const click=name=>button(name).click()
  const visible=text=>page.getByText(text,{exact:true}).first().waitFor()
  const shot=async name=>{
    if(!process.env.CONFLICT_SHOTS)return
    await page.evaluate(()=>document.fonts.ready)
    await page.screenshot({path:join(process.env.CONFLICT_SHOTS,name+'.png'),fullPage:true})
  }
  let deleted=false
  let confirmations=0
  let checked=false
  const writes=[]
  const expiresAt=new Date(Date.now()+900000).toISOString()
  // Все ответы локальные. Внешние переходы и реальные операции с данными исключены.
  await page.route('**/*',route=>{
    const req=route.request()
    const url=new URL(req.url())
    if(url.origin!=='https://localhost:5173')return route.abort()
    if(!url.pathname.startsWith('/api/v1/'))return route.continue()
    const path=url.pathname
    const ok=data=>route.fulfill({json:{data}})
    const conflict=code=>route.fulfill({status:409,json:{code,message:'Conflict'}})
    if(path.endsWith('/csrf'))return ok({csrfToken:'fixture'})
    if(path.endsWith('/me'))return ok({id:'qa',displayName:'Проверка K.Alert'})
    if(path.endsWith('/aaaa'))return ok(team)
    if(path.endsWith('/channels'))return ok({items:deleted?[]:[channel]})
    if(path.endsWith('/channels/123')){
      if(req.method()==='GET')return ok(channel)
      writes.push(req.method())
      deleted=true
      return conflict('delivery_channel_deleted')
    }
    if(path.endsWith('/telegram-chat-connection-requests')){
      return ok({id:'1',status:'WaitingForChat',expiresAt,connectUrl:'https://t.me/fixture_bot?startgroup=fixture'})
    }
    if(path.endsWith('/confirm')){
      confirmations++
      return conflict('connection_request_already_completed')
    }
    if(path.endsWith('/telegram-chat-connection-requests/1')){
      if(confirmations && !checked){
        checked=true
        return ok({id:'1',status:'WaitingForConfirmation',expiresAt})
      }
      return ok({id:'1',status:confirmations?'Completed':'WaitingForConfirmation',chatTitle:'Дежурная смена',expiresAt})
    }
    if(path.endsWith('/occurrences'))return ok({items:[],totalCount:0,page:1,pageSize:3})
    if(path.endsWith('/reminders'))return ok({items:deleted?[]:[reminder],totalCount:deleted?0:1})
    if(path.includes('/reminders/abc')){
      if(req.method()==='GET')return ok({...reminder,status:scenario==='resume'?'Paused':'Active'})
      writes.push(req.method())
      deleted=true
      return conflict('reminder_deleted')
    }
    errors.push(path)
    return route.abort()
  })
  if(scenario==='connect'){
    await page.goto(base+'/channels')
    await click('Подключить Telegram-чат')
    await button('Проверить и подключить').click()
    await visible('Заявка уже выполнена. Уточняем состояние канала.')
    assert.equal(await button('Повторить проверку').count(),0)
    await page.evaluate(()=>window.dispatchEvent(new Event('focus')))
    await visible('Подключение уже завершено')
    await visible('Активен')
    assert(checked)
    assert.equal(confirmations,1)
    await shot(scenario)
  }else if(scenario.startsWith('channel')){
    await page.goto(base+'/channels')
    await click('Настроить')
    if(scenario==='channel-edit'){
      await page.locator('#channelName').fill('Новая смена')
      await click('Сохранить')
    }else{
      await click('Удалить канал')
      await click('Удалить')
    }
    await visible('Канал уже удалён')
    await visible('Пока нет подключённых чатов')
    assert.equal(await page.getByRole('dialog').count(),0)
    assert.deepEqual(writes,[scenario==='channel-edit'?'PATCH':'DELETE'])
    await shot(scenario)
  }else{
    await page.goto(base+'/reminders?reminder=abc')
    if(scenario==='edit'||scenario==='schedule'){
      await click('Редактировать')
      if(scenario==='edit')await page.locator('[name=text]').fill('Проверьте журнал и сообщите о результате.')
      else await page.locator('[name=localTime]').fill('15:00')
      await click('Сохранить')
    }else{
      const actions={pause:['На паузу','Приостановить'],resume:['Возобновить','Возобновить'],remove:['Удалить напоминание','Удалить']}
      const [open,confirm]=actions[scenario]
      await click(open)
      await page.getByRole('dialog').getByRole('button',{name:confirm,exact:true}).click()
    }
    await visible('Напоминание уже удалено')
    const methods={edit:'PATCH',schedule:'PUT',pause:'POST',resume:'POST',remove:'DELETE'}
    assert.deepEqual(writes,[methods[scenario]])
    if(scenario==='edit'){
      assert.equal(await page.locator('textarea[readonly]').inputValue(),'Проверьте журнал и сообщите о результате.')
    }
    if(scenario==='schedule')await page.getByText(/2032-01-31 в 15:00/).waitFor()
    assert.equal(await button('Сохранить').count(),0)
    assert.equal(await button('Редактировать').count(),0)
    await shot(scenario)
    await page.getByText('Вернуться к списку напоминаний').click()
    await visible('Напоминаний пока нет')
  }
  assert.deepEqual(errors,[])
  console.log(scenario,'OK')
  await page.close()
}
try{
  for(const scenario of ['channel-edit','channel-delete','connect','edit','schedule','pause','resume','remove']){
    await check(scenario)
  }
}finally{await browser.close()}
