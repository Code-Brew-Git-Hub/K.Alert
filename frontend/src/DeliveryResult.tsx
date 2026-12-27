import {useState} from 'react'
import {Link, Navigate, useLocation} from 'react-router'
import {ApiError, request} from './api'
import {Dialog, Info} from './ChannelUI'
import {Loading, useHistoryData} from './HistoryData'
import {deliveryLabels, localTime, outcome, type Delivery, type Occurrence} from './historyModel'

type Action = {delivery: Delivery, kind: 'resume' | 'cancel'}
type Details = Occurrence & {deliveries: Delivery[]}

function actionError(error: unknown) {
  if (error instanceof ApiError) {
    if (error.status === 409) return 'Состояние доставки уже изменилось. Проверьте текущий результат.'
    if (error.kind === 'csrf') return 'Защита запроса устарела. Проверьте состояние и подтвердите действие заново.'
    if (error.status === 403) return 'Нет прав на изменение доставки.'
    if (error.status === 404) return 'Доставка больше недоступна.'
  }
  return 'Сервер не подтвердил действие. Проверьте состояние доставки.'
}

function ChatTable({items, ask, team}: {team: string, items: Delivery[], ask: (action: Action) => void}) {
  return <table className="chatTable">
    <thead><tr><th>Telegram-чат</th><th>Состояние</th><th>Время</th><th>Действие</th></tr></thead>
    <tbody>{items.map(delivery => <tr key={delivery.id}>
      <td>{delivery.channelName}
        <div>Попыток: {delivery.attemptCount}</div>
        <details><summary>Адрес чата</summary>{delivery.chatId}</details>
      </td>
      <td><small className={delivery.status}>{deliveryLabels[delivery.status]}</small>
        {delivery.lastError && <div className="attention">Последняя ошибка: {delivery.lastError}</div>}
      </td>
      <td>
        {delivery.nextAttemptAt && <>Следующая попытка<div>{localTime(delivery.nextAttemptAt)}</div></>}
        {delivery.sentAt && <>Принято Telegram<div>{localTime(delivery.sentAt)}</div></>}
        {!delivery.sentAt && !delivery.nextAttemptAt && <>Обновлено<div>{localTime(delivery.updatedAt)}</div></>}
      </td>
      <td>{delivery.status === 'Blocked' ? <div className="chatActions">
        <button onClick={() => ask({delivery, kind: 'resume'})}>Возобновить</button>
        <button className="attention" onClick={() => ask({delivery, kind: 'cancel'})}>Отменить доставку</button>
      </div> : <Link to={team + '/channels?channel=' + encodeURIComponent(delivery.channelId)}>Открыть канал</Link>}</td>
    </tr>)}</tbody>
  </table>
}

function Summary({item}: {item: Details}) {
  const counts = item.deliverySummary
  let title = 'Доставлено в ' + counts.sentCount + ' из ' + counts.totalCount + ' чатов'
  if (counts.totalCount === 1) title = 'Доставлено в ' + counts.sentCount + ' из 1 чата'
  if (item.isSkipped) title = 'Сообщение не отправлялось'
  return <>
    <div className="remHint">{item.titleSnapshot} · Срабатывание {localTime(item.scheduledAt)}</div>
    <div className={item.isFullyDelivered ? 'success' : 'warning'}>
      <Info title={title}>
        {item.isSkipped && 'После подключения канала отправка начнётся со следующего срабатывания.'}
        {counts.blockedCount > 0 && 'Проверьте причину блокировки. Успешные доставки не повторятся.'}
        {counts.retryScheduledCount > 0 && ' При временной ошибке сервис повторит отправку автоматически.'}
        {counts.cancelledCount > 0 && ' Отменённые доставки не повторятся.'}
        {item.isFullyDelivered && 'Telegram принял сообщение во всех чатах.'}
      </Info>
    </div>
    <div className="historyFacts">
      <div>Запланировано<strong>{localTime(item.scheduledAt)}</strong></div>
      <div>Состояние срабатывания<strong>{outcome(item)}</strong></div>
    </div>
  </>
}

export function DeliveryResult({team, id, back}: {team: string, id: string, back: string}) {
  const result = useHistoryData<Details>(team + '/occurrences/' + id)
  const item = result.data
  const [action, ask] = useState<Action>()
  const [busy, setBusy] = useState(false)
  const [notice, setNotice] = useState('')
  const [warning, setWarning] = useState('')
  const [expired, setExpired] = useState(false)
  const location = useLocation()
  async function confirmAction() {
    if (!action || busy) return
    setBusy(true)
    try {
      await request(team + '/deliveries/' + action.delivery.id + '/' + action.kind, 'POST')
      setWarning('')
      setNotice(action.kind === 'resume' ? 'Доставка возвращена в очередь.' : 'Доставка отменена.')
    } catch (error) {
      if (error instanceof ApiError && error.status === 401) setExpired(true)
      if (error instanceof ApiError && error.status === 409) {
        const failed = action.kind === 'cancel' ? 'Не удалось отменить доставку' : 'Не удалось возобновить доставку'
        setWarning(failed + ' в чат «' + action.delivery.channelName + '»')
      } else {
        setWarning('Действие не подтверждено')
      }
      setNotice(actionError(error))
    } finally {
      ask(undefined)
      setBusy(false)
      // Даже при потере ответа сервер мог изменить доставку. Повторяем только чтение.
      result.reload()
    }
  }
  function refresh() {
    setNotice('')
    setWarning('')
    result.reload()
  }
  if (expired) return <Navigate replace to="/login" state={{from: location.pathname + location.search}}/>
  const resume = action?.kind === 'resume'
  const confirmLabel = resume ? 'Возобновить' : 'Отменить доставку'
  const counts = item?.deliverySummary
  return <section className="history">
    <div className="historyHeading"><h1>Результат доставки</h1>
      <button onClick={refresh}>Обновить</button></div>
    {warning && notice && <div role="alert" className="problem deliveryWarning">
      <Info title={warning}>{notice}</Info>
    </div>}
    {!warning && notice && <p role="status">{notice}</p>}
    {!item && <Loading {...result}/>}
    {item && counts && <>
      <Summary item={item}/>
      {!item.isSkipped && <ChatTable team={team} items={item.deliveries} ask={ask}/>}
      {counts.blockedCount > 0 && <div className="problem"><Info title="Есть заблокированные доставки">
        Устраните причину ошибки перед возобновлением. Возобновить или отменить доставку может любой участник команды.
      </Info></div>}
      <details className="snapshotDetails"><summary>Сообщение и сводка</summary>
        <h2>{item.titleSnapshot}</h2><p>{item.textSnapshot}</p>
        <p>Срабатывание создано {localTime(item.createdAt)}</p>
        Ожидают отправки: {counts.pendingCount} · Отправляются: {counts.processingCount} · Ожидают повтора: {counts.retryScheduledCount}
        {' '}· Доставлено: {counts.sentCount} · Требуют вмешательства: {counts.blockedCount} · Отменено: {counts.cancelledCount}
      </details>
      {!item.isSkipped && <p className="remHint">Telegram подтверждает приём сообщения. Прочтение неизвестно.</p>}
    </>}
    <Link to={back}>К истории доставок</Link>
    {action && <Dialog title={resume ? 'Возобновить доставку?' : 'Отменить доставку?'} busy={busy} close={() => ask(undefined)}>
      <p>Чат «{action.delivery.channelName}» ({action.delivery.chatId}).<br/>
        {resume ? 'Убедитесь, что бот снова может отправлять сообщения. Сервис попробует отправить исходное напоминание только в этот чат.'
          : 'Сообщение в этот чат больше не отправится. Восстановить доставку после отмены нельзя.'}
        {' '}Другие чаты это действие не затронет.</p>
      <div className="actions">
        <button disabled={busy} onClick={confirmAction} className={resume ? 'primary' : 'primary danger'}>
          {busy ? 'Подождите…' : confirmLabel}
        </button>
        <button disabled={busy} onClick={() => ask(undefined)}>{resume ? 'Отмена' : 'Вернуться'}</button>
      </div>
    </Dialog>}
  </section>
}
