import {useEffect, useState} from 'react'
import {useNavigate} from 'react-router'
import {ApiError, latest, request} from './api'
import {Dialog, Info} from './ChannelUI'
import {invitationDate, type InvitationStatus} from './Invitation'
import {State} from './State'

type Role = 'Owner' | 'Member'
type Member = {userId: string, displayName: string, role: Role, joinedAt: string}
type Invite = {id: string, createdAt: string, expiresAt: string, status: InvitationStatus}
type CreatedInvite = Invite & {inviteUrl: string}
type Action =
  | {kind: 'role', member: Member}
  | {kind: 'exclude', member: Member}
  | {kind: 'revoke', invitation: Invite}
  | {kind: 'created', invitation: CreatedInvite}
  | {kind: 'lastOwner'}

type Props = {
  teamId: string
  userId: string
  owner: boolean
  leave: () => void
  refreshTeam: () => void
}

const statusLabel = {Active: 'Действует', Accepted: 'Использовано', Revoked: 'Отозвано', Expired: 'Истекло'}
const roleLabel = {Owner: 'Владелец', Member: 'Участник'}

export function LastOwner({close}: {close: () => void}) {
  return <Dialog title="Вы единственный владелец" busy={false} close={close}>
    <p>В команде должен остаться хотя бы один владелец. Сначала назначьте владельцем другого участника. Если вы в команде одни, пригласите коллегу и дождитесь его вступления.</p>
    <button className="primary" onClick={close}>Понятно</button>
  </Dialog>
}

export function LeaveTeam({teamId, name, close}: {teamId: string, name: string, close: () => void}) {
  const navigate = useNavigate()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [lastOwner, setLastOwner] = useState(false)

  async function leave() {
    setBusy(true)
    try {
      await request('/teams/' + teamId + '/leave', 'POST')
      navigate('/', {replace: true})
    } catch (error) {
      if (error instanceof ApiError && error.problem.code === 'last_owner') setLastOwner(true)
      else if (error instanceof ApiError && error.status === 404) navigate('/', {replace: true})
      else if (error instanceof ApiError && error.status === 401) navigate('/login', {replace: true})
      else setError('Не удалось подтвердить выход. Проверьте список команд.')
    } finally {
      setBusy(false)
    }
  }

  if (lastOwner) return <LastOwner close={close}/>
  return <Dialog title="Выйти из команды?" busy={busy} close={close}>
    <p>Вы потеряете доступ к команде «{name}». Созданные вами напоминания продолжат работать.</p>
    {error && <div role="alert">{error}</div>}
    <div className="actions">
      <button className="primary" disabled={busy} onClick={leave}>Выйти</button>
      <button disabled={busy} onClick={close}>Отмена</button>
    </div>
  </Dialog>
}

function CreatedLink({invitation, close}: {invitation: CreatedInvite, close: () => void}) {
  const [notice, setNotice] = useState('')
  async function copy() {
    try {
      await navigator.clipboard.writeText(invitation.inviteUrl)
      setNotice('Ссылка скопирована')
    } catch {
      setNotice('Выделите ссылку и скопируйте её вручную.')
    }
  }
  return <Dialog title="Приглашение создано" busy={false} close={close}>
    <label htmlFor="inviteUrl">Ссылка для вступления</label>
    <input id="inviteUrl" readOnly value={invitation.inviteUrl} onFocus={event => event.target.select()}/>
    <p>Ссылка одноразовая и действует 7 дней, до {invitationDate(invitation.expiresAt)}.<br/>
      Скопируйте её сейчас. После закрытия окна получить её снова нельзя.</p>
    <div role="status">{notice}</div>
    <div className="actions">
      <button className="primary" onClick={copy}>Скопировать ссылку</button>
      <button onClick={close}>Готово</button>
    </div>
  </Dialog>
}

export function Members({teamId, userId, owner, leave, refreshTeam}: Props) {
  const navigate = useNavigate()
  const base = '/teams/' + teamId
  const [members, setMembers] = useState<Member[]>()
  const [invitations, setInvitations] = useState<Invite[]>()
  const [showInvites, setShowInvites] = useState(false)
  const [action, setAction] = useState<Action>()
  const [selectedRole, setSelectedRole] = useState<Role>('Member')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [revision, setRevision] = useState(0)
  const invitationsTab = owner && showInvites

  function reload() {
    setError('')
    setMembers(undefined)
    setInvitations(undefined)
    setRevision(count => count + 1)
  }

  // Пока владелец был в другой вкладке, коллега мог принять приглашение.
  useEffect(() => {
    function refreshList() {
      if (!action && !busy) setRevision(count => count + 1)
    }
    window.addEventListener('focus', refreshList)
    return () => window.removeEventListener('focus', refreshList)
  }, [action, busy])

  useEffect(() => {
    function failed(error: unknown) {
      if (error instanceof ApiError) {
        if (error.status === 401) return navigate('/login', {replace: true, state: {from: base + '/members'}})
        if (error.status === 404) return navigate('/', {replace: true})
        if (error.problem.code === 'forbidden') {
          setShowInvites(false)
          refreshTeam()
        }
      }
      setMembers(undefined)
      setInvitations(undefined)
      setError('Не удалось загрузить список. Проверьте доступ к команде.')
    }

    if (invitationsTab) {
      return latest(signal => request<{items: Invite[]}>(base + '/invitations', 'GET', undefined, signal),
        data => setInvitations(data.items), failed)
    }
    return latest(signal => request<{items: Member[]}>(base + '/members', 'GET', undefined, signal),
      data => setMembers(data.items), failed)
  }, [base, invitationsTab, revision, navigate, refreshTeam])

  function switchTab(invites: boolean) {
    setShowInvites(invites)
    reload()
  }

  function editRole(member: Member) {
    setSelectedRole(member.role)
    setAction({kind: 'role', member})
  }

  async function perform(operation: () => Promise<void>) {
    if (busy) return
    setBusy(true)
    setError('')
    try {
      await operation()
    } catch (error) {
      setAction(undefined)
      if (error instanceof ApiError) {
        if (error.status === 401) return navigate('/login', {replace: true, state: {from: base + '/members'}})
        if (error.problem.code === 'team_not_found') return navigate('/', {replace: true})
        if (error.problem.code === 'last_owner') {
          setAction({kind: 'lastOwner'})
          reload()
          return
        }
        if (error.problem.code === 'forbidden') {
          setShowInvites(false)
          refreshTeam()
          setError('Права изменились. Управление доступно только владельцу.')
          return
        }
        if (error.problem.code === 'invitation_already_accepted') {
          reload()
          setError('По ссылке уже вступили в команду. Отозвать её нельзя.')
          return
        }
      }
      setError('Сервер не подтвердил действие. Обновите список перед повтором.')
    } finally {
      setBusy(false)
    }
  }

  async function createInvite() {
    const invitation = await request<CreatedInvite>(base + '/invitations', 'POST')
    // Ссылка доступна только пока открыто окно. В список и localStorage её не сохраняем.
    setAction({kind: 'created', invitation})
    reload()
  }

  async function confirmAction() {
    if (action?.kind === 'role') {
      await request(base + '/members/' + action.member.userId, 'PATCH', {role: selectedRole})
      if (action.member.userId === userId) refreshTeam()
    }
    if (action?.kind === 'exclude') {
      await request(base + '/members/' + action.member.userId, 'DELETE')
    }
    if (action?.kind === 'revoke') {
      await request(base + '/invitations/' + action.invitation.id, 'DELETE')
    }
    setAction(undefined)
    reload()
  }

  function memberList() {
    if (!members && error) return null
    if (!members) return <State title="Загружаем участников…"/>
    return <>
      <table className="people"><thead><tr>
        <th>Участник</th><th>Роль</th><th>Вступил</th><th aria-label="Действия"/>
      </tr></thead>
        <tbody>{members.map(member => {
          const self = member.userId === userId
          return <tr key={member.userId}>
            <td>{member.displayName}{self && ' · Вы'}</td>
            <td>{roleLabel[member.role]}</td>
            <td>{new Date(member.joinedAt).toLocaleDateString('ru', {dateStyle: 'long'})}</td>
            <td>
              {owner && <button onClick={() => editRole(member)}>Изменить роль</button>}
              {self && <button onClick={leave}>Выход из команды</button>}
            </td>
          </tr>
        })}</tbody>
      </table>
      <Info title="В команде всегда остаётся хотя бы один владелец">
        Участники могут управлять напоминаниями и просматривать историю.
      </Info>
    </>
  }

  function inviteList() {
    if (!invitations && error) return null
    if (!invitations) return <State title="Загружаем приглашения…"/>
    if (!invitations.length) return <State title="Приглашений пока нет"/>
    return <>
      <table className="inviteList"><thead><tr>
        <th>Создано</th><th>Действует до</th><th>Состояние</th><th aria-label="Действия"/>
      </tr></thead>
        <tbody>{invitations.map(invite => <tr key={invite.id}>
          <td>{invitationDate(invite.createdAt)}</td>
          <td>{invitationDate(invite.expiresAt)}</td>
          <td><small className={invite.status.toLowerCase()}>{statusLabel[invite.status]}</small></td>
          <td>{invite.status === 'Active' &&
            <button onClick={() => setAction({kind: 'revoke', invitation: invite})}>Отозвать</button>}</td>
        </tr>)}</tbody>
      </table>
      <p>Ссылка доступна только сразу после создания. В списке ссылки не отображаются.</p>
    </>
  }

  function close() {
    if (action?.kind === 'created') reload()
    setAction(undefined)
  }
  return <>
    <div className="row">
      <div><h1>Участники</h1>{invitationsTab ? 'Приглашайте коллег одноразовыми ссылками.' : 'Роли определяют доступ к управлению командой.'}</div>
      {owner && <button className="primary inviteButton" disabled={busy} onClick={() => perform(createInvite)}>
        <img alt="" src="/588-1.svg"/>Пригласить
      </button>}
    </div>
    <div className="tabs">
      <button aria-pressed={!invitationsTab} onClick={() => switchTab(false)}>Участники</button>
      {owner && <button aria-pressed={invitationsTab} onClick={() => switchTab(true)}>Приглашения</button>}
    </div>
    {error && <p role="alert">{error} <button onClick={reload}>Обновить список</button></p>}
    {invitationsTab ? inviteList() : memberList()}
    {owner && action?.kind === 'created' && <CreatedLink invitation={action.invitation} close={close}/>}
    {action?.kind === 'lastOwner' && <LastOwner close={close}/>}
    {owner && action && action.kind !== 'created' && action.kind !== 'lastOwner' &&
      <Dialog title={{role: 'Изменить роль', exclude: 'Исключить участника?', revoke: 'Отозвать приглашение?'}[action.kind]}
        busy={busy} close={close}>
        {action.kind === 'role' && <>
          <label htmlFor="role">{action.member.displayName}</label>
          <select className="roleSelect" id="role" disabled={busy} value={selectedRole}
            onChange={event => setSelectedRole(event.target.value as Role)}>
            <option value="Member">Участник</option>
            <option value="Owner">Владелец</option>
          </select>
          <p>Владелец управляет участниками, приглашениями и каналами. Участник управляет напоминаниями.</p>
          {action.member.userId === userId
            ? <p>Сняв с себя роль владельца, вы потеряете доступ к управлению командой.</p>
            : <button className="remove" disabled={busy} onClick={() => setAction({kind: 'exclude', member: action.member})}>Исключить из команды</button>}
        </>}
        {action.kind === 'exclude' && <p>Участник «{action.member.displayName}» потеряет доступ к команде. Для возвращения понадобится новое приглашение.</p>}
        {action.kind === 'revoke' && <p>По ссылке от {invitationDate(action.invitation.createdAt)} больше нельзя будет вступить в команду.</p>}
        <div className="actions">
          <button className={action.kind === 'role' ? 'primary' : 'primary danger'}
            disabled={busy || (action.kind === 'role' && action.member.role === selectedRole)}
            onClick={() => perform(confirmAction)}>
            {{role: 'Сохранить', exclude: 'Исключить', revoke: 'Отозвать'}[action.kind]}
          </button>
          <button disabled={busy} onClick={close}>Отмена</button>
        </div>
      </Dialog>}
  </>
}
