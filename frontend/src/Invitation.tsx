import {useEffect, useState} from 'react'
import {Link, useNavigate} from 'react-router'
import {ApiError, latest, request} from './api'
import {State} from './State'
import './members.css'

export type InvitationStatus = 'Active' | 'Expired' | 'Accepted' | 'Revoked'

type Preview = {
  teamName: string
  expiresAt: string
  status: InvitationStatus
}

export function invitationDate(value: string) {
  return new Date(value).toLocaleString('ru', {
    day: 'numeric', month: 'long', year: 'numeric', hour: '2-digit', minute: '2-digit'
  })
}

export function validInvitationPath(path: string) {
  return /^\/invitations\/[A-Za-z0-9_-]{43}$/.test(path)
}

const messages: Record<string, string> = {
  invitation_already_accepted: 'Приглашение уже использовано',
  invitation_revoked: 'Приглашение отозвано',
  invitation_expired: 'Срок приглашения истёк',
  invitation_not_found: 'Приглашение не найдено',
  validation_error: 'Некорректная ссылка',
  already_team_member: 'Вы уже в команде. Ссылка осталась действующей.'
}

export function Invitation({path, signedIn}: {path: string, signedIn: boolean}) {
  const navigate = useNavigate()
  const [preview, setPreview] = useState<Preview>()
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [attempt, setAttempt] = useState(0)

  function handleError(error: unknown) {
    if (error instanceof ApiError && error.status === 401) {
      navigate('/login', {replace: true, state: {from: path}})
      return
    }
    const code = error instanceof ApiError && error.problem.code
    setError(code && messages[code] ? code : 'network')
  }

  useEffect(() => {
    if (!validInvitationPath(path)) return
    return latest(
      signal => request<Preview>(path, 'GET', undefined, signal),
      setPreview,
      error => {
        const code = error instanceof ApiError && error.problem.code
        setError(code && messages[code] ? code : 'network')
      }
    )
  }, [path, attempt])

  // Просмотр ссылки и вход в аккаунт сами по себе не означают согласие вступить.
  async function accept() {
    if (busy) return
    setBusy(true)
    try {
      const team = await request<{id: string}>(path + '/accept', 'POST')
      navigate('/teams/' + team.id + '/reminders', {replace: true})
    } catch (error) {
      handleError(error)
    } finally {
      setBusy(false)
    }
  }

  function content() {
    if (error === 'network') {
      return <State title="Не удалось проверить приглашение" retry={() => {
        setError('')
        setPreview(undefined)
        setAttempt(count => count + 1)
      }}/>
    }
    if (error === 'already_team_member') {
      return <><h1>Вы уже в команде</h1><p>Ссылка осталась действующей.</p><Link to="/">Мои команды</Link></>
    }
    let reason = messages[error]
    if (!validInvitationPath(path)) reason = messages.validation_error
    if (preview?.status === 'Expired') reason = messages.invitation_expired
    if (preview?.status === 'Revoked') reason = messages.invitation_revoked
    if (reason) return <><h1>{reason}</h1><p>Попросите владельца команды прислать новую ссылку.</p><Link to="/">Мои команды</Link></>
    if (!preview) return <State title="Проверяем приглашение…"/>

    // Только сервер знает, кто использовал ссылку. Для того же участника он вернёт команду.
    const accepted = preview.status === 'Accepted'
    return <>
      <h1>{accepted ? 'Приглашение уже использовано' : 'Вступление в команду'}</h1>
      <h2>{preview.teamName}</h2>
      {accepted
        ? <p>Если вы уже вступили по этой ссылке, откройте команду. Иначе попросите новую ссылку.</p>
        : <p>Вы получите роль участника и сможете управлять напоминаниями.<br/>Ссылка действует до {invitationDate(preview.expiresAt)}.</p>}
      {signedIn
        ? <button className="primary" disabled={busy} onClick={accept}>{accepted ? 'Открыть команду' : 'Вступить в команду'}</button>
        : <>
          <Link className="primary" to="/login" state={{from: path}}>Войти</Link>
          {!accepted && <Link to="/register" state={{from: path}}>Зарегистрироваться</Link>}
        </>}
    </>
  }

  return <main className="joinTeam"><section>{content()}</section></main>
}
