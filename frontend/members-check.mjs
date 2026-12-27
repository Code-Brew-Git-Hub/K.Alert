import {chromium} from 'playwright-core'
import assert from 'node:assert/strict'

const manual = process.argv.includes('--manual')
const browser = await chromium.launch({channel: 'chrome', headless: !manual})
const base = 'https://localhost:5173'
const teamUrl = base + '/teams/aaaa/members'
const team = {id: 'aaaa', name: 'Платформа'}
const members = [
  {userId: 'owner', displayName: 'Дмитрий', role: 'Owner', joinedAt: '2026-11-12T10:00:00Z'},
  {userId: 'member', displayName: 'Алексей', role: 'Member', joinedAt: '2026-11-16T10:00:00Z'}
]
const invitations = []
const errors = []
let forbiddenCalls = 0

function newInvitation(status) {
  const id = String(invitations.length + 1)
  const daysAgo = {Expired: 11, Accepted: 3, Active: 0}
  const created = Date.now() - daysAgo[status] * 86400000
  const invitation = {
    id, status, createdAt: new Date(created).toISOString(),
    expiresAt: new Date(created + 7 * 86400000).toISOString(),
    inviteUrl: base + '/invitations/' + id.padStart(43, 'x')
  }
  invitations.unshift(invitation)
  return invitation
}

async function openBrowser(userId, address) {
  const context = await browser.newContext({viewport: {width: 1440, height: 900}})
  const page = await context.newPage()
  page.setDefaultTimeout(5000)
  if (manual) {
    const name = userId === 'owner' ? 'Дмитрий' : 'Мария'
    await context.addInitScript(person => {
      document.addEventListener('DOMContentLoaded', () => {
        document.title = person + ' · Тест 09'
      })
    }, name)
  }
  if (!manual) {
    // Проверяем копирование без изменения системного буфера пользователя.
    await context.addInitScript(() => {
      Object.defineProperty(navigator, 'clipboard', {value: {
        writeText: async value => { window.copiedInvite = value }
      }})
    })
  }
  context.on('weberror', event => errors.push(event.error().message))
  // Все вкладки одного окна работают с одним тестовым пользователем.
  await context.route('**/api/v1/**', async route => {
    const req = route.request()
    const method = req.method()
    const path = new URL(req.url()).pathname.slice('/api/v1'.length)
    const ok = data => route.fulfill({json: {data}})
    const done = () => route.fulfill({status: 204})
    const fail = (status, code) => route.fulfill({status, json: {code}})
    const self = members.find(person => person.userId === userId)
    const currentTeam = {...team, currentUserRole: self?.role}
    if (path === '/auth/csrf') return ok({csrfToken: 'fixture'})
    if (path === '/auth/me') {
      if (!userId) return fail(401, 'unauthorized')
      return ok({id: userId, displayName: self?.displayName || 'Мария'})
    }
    if (path === '/teams') return ok({items: self ? [currentTeam] : []})
    if (method !== 'GET') assert.equal(req.headers()['x-csrf-token'], 'fixture')
    if (path.startsWith('/invitations/')) {
      const invite = invitations.find(row => row.inviteUrl === base + '/invitations/' + path.split('/')[2])
      if (!invite) return fail(404, 'invitation_not_found')
      if (method === 'GET') return ok({teamName: team.name, status: invite.status, expiresAt: invite.expiresAt})
      assert(path.endsWith('/accept') && method === 'POST')
      if (invite.status === 'Accepted') {
        if (self && invite.acceptedBy === userId) return ok(currentTeam)
        return fail(409, 'invitation_already_accepted')
      }
      if (invite.status !== 'Active') return fail(410, 'invitation_revoked')
      if (self) return fail(409, 'already_team_member')
      invite.status = 'Accepted'
      invite.acceptedBy = userId
      members.push({userId, displayName: 'Мария', role: 'Member', joinedAt: new Date().toISOString()})
      return ok({...team, currentUserRole: 'Member'})
    }
    if (!self) return fail(404, 'team_not_found')
    if (path === '/teams/aaaa') return ok(currentTeam)
    if (path === '/teams/aaaa/reminders') return ok({items: [], totalCount: 0})
    if (path === '/teams/aaaa/members') return ok({items: members})
    const leaving = path === '/teams/aaaa/leave'
    if (!leaving && self.role !== 'Owner') {
      forbiddenCalls++
      return fail(403, 'forbidden')
    }
    if (path === '/teams/aaaa/invitations') {
      if (method === 'POST') return ok(newInvitation('Active'))
      return ok({items: invitations.map(({id, status, createdAt, expiresAt}) => ({id, status, createdAt, expiresAt}))})
    }
    const target = path.split('/').pop()
    if (path.startsWith('/teams/aaaa/invitations/')) {
      assert.equal(method, 'DELETE')
      const invite = invitations.find(row => row.id === target)
      if (invite.status === 'Accepted') return fail(409, 'invitation_already_accepted')
      invite.status = 'Revoked'
      return done()
    }
    const person = leaving ? self : members.find(row => row.userId === target)
    if (!person) return fail(404, 'team_member_not_found')
    const owners = members.filter(row => row.role === 'Owner')
    if (person.role === 'Owner' && owners.length === 1) return fail(409, 'last_owner')
    if (method === 'PATCH') {
      person.role = req.postDataJSON().role
      return ok(person)
    }
    assert.equal(method, leaving ? 'POST' : 'DELETE')
    members.splice(members.indexOf(person), 1)
    return done()
  })
  await page.goto(address)
  return page
}

const button = (page, name) => page.getByRole('button', {name, exact: true})
const visible = (page, text) => page.getByText(text, {exact: true}).first().waitFor()
const shot = (page, name) => page.screenshot({path: 'dist/qa09/' + name + '.png'})
const edit = (page, name) => button(page.locator('tr').filter({hasText: name}), 'Изменить роль').click()

try {
  const expired = newInvitation('Expired')
  const used = newInvitation('Accepted')
  const owner = await openBrowser('owner', teamUrl)
  await visible(owner, 'Дмитрий · Вы')
  if (manual) {
    await openBrowser('guest', base)
    console.log('Два окна с имитацией API. Во втором откройте ссылку из первого.')
    await new Promise(resolve => browser.on('disconnected', resolve))
    process.exit(0)
  }
  await owner.evaluate(() => document.fonts.ready)
  await shot(owner, 'members')
  await button(owner, 'Выход из команды').click()
  await button(owner.getByRole('dialog'), 'Выйти').click()
  await visible(owner, 'Вы единственный владелец')
  await shot(owner, 'last-owner')
  await button(owner, 'Понятно').click()
  await button(owner, 'Пригласить').click()
  const url = await owner.locator('#inviteUrl').inputValue()
  await button(owner, 'Скопировать ссылку').click()
  await visible(owner, 'Ссылка скопирована')
  assert(await owner.evaluate(() => window.copiedInvite === document.querySelector('#inviteUrl').value))
  await button(owner, 'Готово').click()
  await button(owner, 'Приглашения').click()
  await visible(owner, 'Действует')
  await shot(owner, 'invitations')
  assert(!(await owner.locator('body').innerText()).includes(url))
  const guest = await openBrowser('', url)
  await guest.getByRole('link', {name: 'Войти'}).waitFor()
  await guest.getByRole('link', {name: 'Зарегистрироваться'}).click()
  await guest.getByRole('heading', {name: 'Создать аккаунт'}).waitFor()
  await guest.getByRole('link', {name: 'Войти'}).click()
  assert(await guest.evaluate(() => history.state.usr.from.startsWith('/invitations/')))
  await guest.goto(expired.inviteUrl)
  await visible(guest, 'Срок приглашения истёк')
  await guest.goto(used.inviteUrl)
  await visible(guest, 'Приглашение уже использовано')
  const existing = await openBrowser('member', url)
  await button(existing, 'Вступить в команду').click()
  await visible(existing, 'Вы уже в команде')
  const guestWindow = await openBrowser('guest', base)
  await visible(guestWindow, 'Начните со своей команды')
  // Ссылку из первого окна открываем в третьей вкладке второго окна.
  const guestContext = guestWindow.context()
  await guestContext.newPage()
  const colleague = await guestContext.newPage()
  colleague.setDefaultTimeout(5000)
  await colleague.goto(url)
  await button(colleague, 'Вступить в команду').waitFor()
  await shot(colleague, 'join')
  await button(colleague, 'Вступить в команду').click()
  await visible(colleague, 'Напоминаний пока нет')
  await colleague.goto(url)
  await button(colleague, 'Открыть команду').click()
  await visible(colleague, 'Напоминаний пока нет')
  await colleague.goto(teamUrl)
  await visible(colleague, 'Мария · Вы')
  assert.equal(await button(colleague, 'Пригласить').count(), 0)
  assert.equal(await button(colleague, 'Изменить роль').count(), 0)
  await button(owner, 'Отозвать').click()
  await button(owner.getByRole('dialog'), 'Отозвать').click()
  await owner.getByText(/уже вступили/).waitFor()
  await button(owner, 'Пригласить').click()
  const second = await owner.locator('#inviteUrl').inputValue()
  await button(owner, 'Готово').click()
  await button(owner, 'Отозвать').click()
  await button(owner.getByRole('dialog'), 'Отозвать').click()
  await visible(owner, 'Отозвано')
  await guest.goto(second)
  await visible(guest, 'Приглашение отозвано')
  await button(owner, 'Участники').click()
  await edit(owner, 'Дмитрий')
  await owner.locator('#role').selectOption('Member')
  await button(owner, 'Сохранить').click()
  await visible(owner, 'Вы единственный владелец')
  await button(owner, 'Понятно').click()
  await edit(owner, 'Алексей')
  await owner.locator('#role').selectOption('Owner')
  await shot(owner, 'role')
  await button(owner, 'Сохранить').click()
  await owner.locator('tr').filter({hasText: 'Алексей'}).getByText('Владелец').waitFor()
  await edit(owner, 'Мария')
  await button(owner, 'Исключить из команды').click()
  await button(owner, 'Исключить').click()
  await visible(owner, 'Алексей')
  await colleague.evaluate(() => window.dispatchEvent(new Event('focus')))
  await colleague.getByText(/Команда недоступна|Начните со своей команды/).first().waitFor()
  await edit(owner, 'Дмитрий')
  await owner.locator('#role').selectOption('Member')
  await button(owner, 'Сохранить').click()
  await visible(owner, 'Участник команды')
  assert.equal(await button(owner, 'Пригласить').count(), 0)
  await button(owner, 'Выйти из команды').click()
  await button(owner.getByRole('dialog'), 'Выйти').click()
  await visible(owner, 'Начните со своей команды')
  assert.equal(forbiddenCalls, 0)
  assert.deepEqual(errors, [])
  console.log('Chrome OK: invite, guest, join, already member, accepted, expired, revoke, race, roles, removal, leave, last owner')
} finally {
  await browser.close()
}
