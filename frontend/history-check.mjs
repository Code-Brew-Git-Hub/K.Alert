import assert from 'node:assert/strict'
import {chromium} from 'playwright-core'

const manual = process.argv.includes('--manual')
const site = 'https://localhost:5173'
const team = '/teams/aaaa'
const historyUrl = site + team + '/history'
const tomorrow = new Date()
tomorrow.setDate(tomorrow.getDate() + 1)
tomorrow.setHours(9, 30, 0, 0)
const reminder = {
  id: 'abc', title: 'Проверить копии сервера', text: 'Текущая версия сообщения',
  version: '1', status: 'Active', repeatUnit: 'Day', repeatInterval: 1,
  timeZoneId: 'Asia/Yekaterinburg', startLocalDate: '2025-11-25', localTime: '09:30:00',
  nextOccurrenceAt: tomorrow.toISOString(),
}
const statuses = ['Sent', 'Blocked', 'RetryScheduled', 'Processing', 'Pending', 'Cancelled']
function makeOccurrence(index) {
  const date = new Date()
  date.setDate(date.getDate() - index - 1)
  date.setHours(9, 30, 0, 0)
  const scheduledAt = date.toISOString()
  const deleted = index % 4 === 2
  const examples = [['Sent', 'Blocked'], ['Sent', 'Sent'], [], ['RetryScheduled', 'Processing'], ['Cancelled', 'Pending']]
  const deliveries = examples[index % examples.length].map((status, chat) => {
    const updatedAt = new Date(date.getTime() + (chat + 2) * 1000).toISOString()
    return {
      id: String(100 + index * 2 + chat), channelId: chat ? 'ddd' : 'ccc', channelName: chat ? 'Дежурная смена' : 'Платформа',
      chatId: String(-10001 - chat), status, attemptCount: status === 'Pending' ? 0 : 1,
      sentAt: status === 'Sent' ? updatedAt : null, updatedAt,
      nextAttemptAt: ['Pending', 'RetryScheduled'].includes(status) ? new Date(Date.now() + 600000).toISOString() : null,
      lastError: {Blocked: 'Бот не может отправлять сообщения в чат', RetryScheduled: 'Telegram временно недоступен'}[status] ?? null,
    }
  })
  let title = 'Проверить резервные копии'
  if (deleted) title = 'Проверить доступы'
  if (index === 20) title = 'Я'.repeat(200)
  return {
    id: String(index + 1), reminderId: deleted ? 'def' : reminder.id,
    titleSnapshot: title, textSnapshot: 'Проверьте журнал и сообщите о результате.',
    scheduledAt, createdAt: new Date(date.getTime() + 1000).toISOString(), deliveries,
  }
}
function summary({deliveries, ...item}) {
  const counts = {totalCount: deliveries.length}
  for (const status of statuses) {
    const key = status[0].toLowerCase() + status.slice(1) + 'Count'
    counts[key] = deliveries.filter(chat => chat.status === status).length
  }
  return {...item, deliverySummary: counts, isSkipped: !deliveries.length,
    isFullyDelivered: deliveries.length > 0 && counts.sentCount === deliveries.length}
}

const records = Array.from({length: 25}, (_, index) => makeOccurrence(index))
const writes = []
const errors = []
let failure = 0
async function handle(route, role) {
  const req = route.request()
  const url = new URL(req.url())
  const path = url.pathname.slice('/api/v1'.length)
  const params = url.searchParams
  const ok = data => route.fulfill({json: {data}})
  const fail = (status, code) => route.fulfill({status, json: {code}})
  if (path === '/auth/csrf') return ok({csrfToken: 'fixture'})
  if (path === '/auth/me') return ok({id: role, displayName: role === 'Owner' ? 'Дмитрий' : 'Мария'})
  const currentTeam = {id: 'aaaa', name: manual ? (process.argv.includes('--step5') ? 'Тест 10 · Шаг 5' : 'Тест 10 · Платформа') : 'Платформа', currentUserRole: role}
  if (path === team) return ok(currentTeam)
  if (path === '/teams') return ok({items: [currentTeam]})
  if (path === team + '/reminders' && req.method() === 'GET') return ok({items: [reminder], totalCount: 1})
  if (path === team + '/reminders/abc' && req.method() === 'GET') return ok(reminder)
  if (path === team + '/channels') return ok({items: [{id: 'ccc', name: 'Платформа', type: 'Telegram', isEnabled: true}]})
  if (path === team + '/occurrences') {
    const page = Number(params.get('page'))
    const pageSize = Number(params.get('pageSize'))
    const rows = records.filter(item => {
      if (params.has('reminderId') && params.get('reminderId') !== item.reminderId) return false
      if (Date.parse(item.scheduledAt) < Date.parse(params.get('scheduledFrom'))) return false
      if (Date.parse(item.scheduledAt) > Date.parse(params.get('scheduledTo'))) return false
      return true
    })
    return ok({page, pageSize, totalCount: rows.length, items: rows.slice((page - 1) * pageSize, page * pageSize).map(summary)})
  }
  if (path.startsWith(team + '/occurrences/')) {
    const row = records.find(item => path.endsWith('/' + item.id))
    if (!row) return fail(404, 'occurrence_not_found')
    return ok({...summary(row), deliveries: row.deliveries})
  }
  if (req.method() === 'POST' && path.startsWith(team + '/deliveries/')) {
    const [id, action] = path.split('/').slice(-2)
    writes.push({id, action, role})
    if (req.postData() !== null || !req.headers()['x-csrf-token']) return fail(403, 'csrf_validation_failed')
    if (failure) return fail(failure, 'error')
    const delivery = records.flatMap(row => row.deliveries).find(chat => chat.id === id)
    if (!delivery) return fail(404, 'delivery_not_found')
    if (delivery.status === 'Cancelled' && action === 'cancel') return ok(delivery)
    if (delivery.status !== 'Blocked') return fail(409, 'invalid_delivery_state')
    delivery.updatedAt = new Date().toISOString()
    if (action === 'resume') {
      delivery.status = 'Pending'
      delivery.lastError = null
      delivery.nextAttemptAt = delivery.updatedAt
    } else if (action === 'cancel') {
      delivery.status = 'Cancelled'
      delivery.nextAttemptAt = null
    } else return fail(400, 'unexpected_action')
    return ok(delivery)
  }
  return fail(404, 'example_not_found')
}

const browser = await chromium.launch({channel: 'chrome', headless: !manual})
async function open(role, timezoneId = 'Asia/Yekaterinburg') {
  const context = await browser.newContext({
    viewport: manual ? null : {width: 1440, height: 900}, timezoneId, serviceWorkers: 'block',
  })
  context.setDefaultTimeout(6000)
  context.on('page', page => page.on('pageerror', error => errors.push(error.message)))
  // Во всех вкладках этого окна API заменён примерами, неизвестные запросы тоже не уходят на сервер.
  await context.route('**/api/**', route => handle(route, role))
  const page = await context.newPage()
  if (manual && process.argv.includes('--step5')) {
    await page.goto(historyUrl + '?occurrence=1')
    await page.reload()
    await page.locator('.chatActions').waitFor()
    console.log(role, await page.evaluate(() => [innerWidth, document.body.clientWidth]))
    await page.screenshot({path: 'dist/qa10/step5-' + role + '.png'})
    return page
  }
  await page.goto(historyUrl)
  await page.locator('.historyTable').waitFor()
  return page
}

const exact = (page, name) => page.getByText(name, {exact: true})
async function screenshot(page, name) {
  await page.evaluate(() => document.fonts.ready)
  await page.screenshot({path: 'dist/qa10/' + name + '.png'})
}
async function confirm(page, name) {
  await exact(page, name).click()
  await page.getByRole('dialog').getByRole('button', {name, exact: true}).click()
}
async function check(owner, member) {
  const rows = owner.locator('.historyTable tbody tr')
  assert.equal(await rows.count(), 20)
  await screenshot(owner, 'history')
  await exact(owner, 'Далее').click()
  await owner.getByText(/Страница 2 из 2/).waitFor()
  assert.equal(await rows.count(), 5)
  assert(await owner.evaluate(() => document.body.scrollWidth <= innerWidth))
  await owner.locator('.historyFilters select').first().selectOption('abc')
  await owner.waitForURL(/reminderId=abc/)
  assert(!owner.url().includes('page='))
  await rows.first().waitFor()
  assert.equal(await rows.count(), records.filter(row => row.reminderId === 'abc').length)
  const archived = owner.locator('option[value="def"]')
  assert.equal(await archived.count(), 1)
  await owner.reload()
  await rows.first().waitFor()
  await archived.waitFor({state: 'attached'})
  await screenshot(owner, 'filtered')
  await owner.locator('.historyFilters select').last().selectOption('custom')
  const from = owner.getByLabel('С', {exact: true})
  const to = owner.getByLabel('По включительно')
  await from.fill('2026-03-30')
  await to.fill('2026-03-29')
  await owner.getByRole('alert').waitFor()
  const pending = owner.waitForRequest(req => req.url().includes('/occurrences?') && req.url().includes('scheduledTo=2026-03-30'))
  await to.fill('2026-03-30')
  const params = new URL((await pending).url()).searchParams
  assert.equal(params.get('scheduledFrom'), '2026-03-29T19:00:00.000Z')
  assert.equal(params.get('scheduledTo'), '2026-03-30T18:59:59.999999Z')
  assert.equal(params.get('reminderId'), 'abc')
  await exact(owner, 'Срабатываний по этим условиям нет').waitFor()
  await exact(owner, 'Показать всю историю команды').click()
  await owner.getByRole('link', {name: 'Проверить доступы'}).first().click()
  await owner.waitForURL(/reminderId=def/)
  await owner.reload()
  await rows.first().waitFor()
  assert.equal(await rows.count(), 6)
  await exact(owner, 'Подробнее').first().click()
  await owner.locator('.warning').waitFor()
  assert.equal(await owner.locator('.chatTable').count(), 0)
  await screenshot(owner, 'skipped')
  await owner.goto(site + team + '/reminders?reminder=abc')
  await rows.first().waitFor()
  assert.equal(await rows.count(), 3)
  await exact(owner, reminder.title).first().waitFor()
  await exact(owner, 'Проверить резервные копии').first().waitFor()
  await screenshot(owner, 'card')
  await exact(owner, 'Вся история напоминания').click()
  await owner.waitForURL(/history.*reminderId=abc/)
  for (const page of [owner, member]) {
    await exact(page, 'Подробнее').first().click()
    await exact(page, 'Возобновить').waitFor()
  }
  await screenshot(owner, 'detail')
  await exact(owner, 'Возобновить').click()
  await screenshot(owner, 'resume')
  await exact(owner, 'Отмена').click()
  assert.equal(writes.length, 0)
  const sent = structuredClone(records[0].deliveries[0])
  await confirm(member, 'Возобновить')
  await member.locator('small.Pending').waitFor()
  await member.getByText(/Следующая попытка/).waitFor()
  await confirm(owner, 'Отменить доставку')
  const warning = owner.getByRole('alert')
  await warning.getByText(/Состояние доставки уже изменилось/).waitFor()
  assert.match(await warning.innerText(), /Не удалось отменить доставку в чат «Дежурная смена»/)
  await owner.locator('small.Pending').waitFor()
  await screenshot(owner, 'conflict')
  await owner.locator('small.Pending').waitFor()
  assert.deepEqual(records[0].deliveries[0], sent)
  assert.deepEqual(writes, [{id: '101', action: 'resume', role: 'Member'}, {id: '101', action: 'cancel', role: 'Owner'}])
  const other = await owner.context().newPage()
  await other.goto(historyUrl + '?occurrence=6')
  await exact(other, 'Отменить доставку').click()
  await screenshot(other, 'cancel')
  await exact(other, 'Вернуться').click()
  for (failure of [500, 403]) {
    await confirm(other, 'Отменить доставку')
    await other.getByText(/Сервер не подтвердил|Нет прав/).waitFor()
    await exact(other, 'Возобновить').waitFor()
  }
  failure = 0
  await confirm(other, 'Отменить доставку')
  await exact(other, 'Отменено').waitFor()
  assert.equal(records[5].deliveries[1].status, 'Cancelled')
  assert.equal(writes.length, 5)
  await other.goto(historyUrl + '?occurrence=4')
  await other.getByText(/Telegram временно недоступен/).waitFor()
  await other.locator('small.Processing').waitFor()
  await screenshot(other, 'retry')
  await other.goto(historyUrl + '?occurrence=999')
  await other.getByText(/Срабатывание не найдено/).waitFor()
  await other.route('**/occurrences?pageSize=20*', route => route.abort(), {times: 1})
  await exact(other, 'К истории доставок').click()
  await exact(other, 'Повторить загрузку').click()
  await other.locator('.historyTable').waitFor()
  await other.goto(historyUrl + '?period=all&page=100')
  await exact(other, 'На первую страницу').click()
  await other.locator('.historyTable').waitFor()
  await other.goto(historyUrl + '?occurrence=2')
  await other.locator('.success').waitFor()
  assert.equal(await other.locator('.chatActions').count(), 0)
  await other.locator('.snapshotDetails summary').click()
  await other.getByText(/Срабатывание создано/).waitFor()
  await exact(other, 'Открыть канал').first().click()
  await other.locator('.selectedChannel').waitFor()
  await other.goto(historyUrl + '?occurrence=2')
  await exact(other, 'Открыть канал').last().click()
  await other.getByText(/Канал больше не отображается/).waitFor()
  await other.goto(historyUrl + '?occurrence=2')
  await other.locator('.success').waitFor()
  await other.route('**/occurrences/*', route => route.fulfill({status: 401, json: {code: 'unauthorized'}}))
  await exact(other, 'Обновить').click()
  await other.waitForURL('**/login')
  const berlin = await open('Member', 'Europe/Berlin')
  for (const [day, start, end] of [
    ['2026-03-29', '2026-03-28T23:00:00.000Z', '2026-03-29T21:59:59.999999Z'],
    ['2026-10-25', '2026-10-24T22:00:00.000Z', '2026-10-25T22:59:59.999999Z'],
  ]) {
    const query = berlin.waitForRequest('**/occurrences?*scheduledFrom=*')
    await berlin.goto(historyUrl + '?from=' + day + '&to=' + day)
    const actual = new URL((await query).url()).searchParams
    assert.equal(actual.get('scheduledFrom'), start)
    assert.equal(actual.get('scheduledTo'), end)
  }
  assert.deepEqual(errors, [])
  console.log('History OK: filters, dates, paging, snapshots, roles, new tab, conflict, cancel, retry and errors')
}

try {
  const owner = await open('Owner')
  const member = await open('Member')
  if (manual) {
    console.log('Тест 10. Дмитрий — владелец, Мария — участник. Все операции только на примерах.')
    await new Promise(resolve => browser.on('disconnected', resolve))
  } else {
    await check(owner, member)
  }
} finally {
  if (browser.isConnected()) await browser.close()
}
