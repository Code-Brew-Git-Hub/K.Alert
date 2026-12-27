export const deliveryLabels = {
  Pending: 'Ожидает отправки',
  Processing: 'Отправляется',
  RetryScheduled: 'Ожидает повтора',
  Sent: 'Доставлено',
  Blocked: 'Требует вмешательства',
  Cancelled: 'Отменено',
}

export type Delivery = {
  id: string
  channelId: string
  channelName: string
  chatId: string
  status: keyof typeof deliveryLabels
  attemptCount: number
  nextAttemptAt: string | null
  sentAt: string | null
  lastError: string | null
  updatedAt: string
}

export type Occurrence = {
  id: string
  reminderId: string
  titleSnapshot: string
  textSnapshot: string
  scheduledAt: string
  createdAt: string
  isSkipped: boolean
  isFullyDelivered: boolean
  deliverySummary: {
    totalCount: number
    pendingCount: number
    processingCount: number
    retryScheduledCount: number
    sentCount: number
    blockedCount: number
    cancelledCount: number
  }
}

export function outcome(item: Occurrence) {
  const counts = item.deliverySummary
  if (item.isSkipped) return 'Пропущено — нет активных каналов'
  if (item.isFullyDelivered) return 'Доставлено'
  if (counts.sentCount) return 'Доставлено частично'
  if (counts.blockedCount) return deliveryLabels.Blocked
  if (counts.processingCount) return deliveryLabels.Processing
  if (counts.retryScheduledCount) return deliveryLabels.RetryScheduled
  if (counts.pendingCount) return deliveryLabels.Pending
  return deliveryLabels.Cancelled
}

export function localTime(utc: string) {
  return new Date(utc).toLocaleString('ru', {
    day: 'numeric', month: 'short', year: 'numeric',
    hour: '2-digit', minute: '2-digit', second: '2-digit', timeZoneName: 'shortOffset',
  }).replace('GMT', 'UTC')
}

export function calendarDate(day: Date) {
  const month = String(day.getMonth() + 1).padStart(2, '0')
  const date = String(day.getDate()).padStart(2, '0')
  return [String(day.getFullYear()).padStart(4, '0'), month, date].join('-')
}

export function lastMonth(today = new Date()) {
  const first = new Date(today)
  first.setDate(today.getDate() - 29)
  return {from: calendarDate(first), to: calendarDate(today)}
}

function localDay(value: string) {
  const date = new Date(value + 'T00:00:00')
  if (!/^[0-9]{4}-[0-9]{2}-[0-9]{2}$/.test(value) || value.startsWith('0000') || calendarDate(date) !== value) {
    throw new Error('Проверьте дату.')
  }
  return date
}

export function historyQuery(filters: URLSearchParams, pageSize = 20) {
  const page = Number(filters.get('page'))
  const query = new URLSearchParams({pageSize: String(pageSize)})
  query.set('page', Number.isInteger(page) && page > 0 && page <= 2147483647 ? String(page) : '1')
  const reminder = filters.get('reminderId')
  if (reminder) query.set('reminderId', reminder)
  const from = filters.get('from')
  const to = filters.get('to')
  if (from && to && from > to) throw new Error('Дата начала позже даты окончания.')
  if (from) query.set('scheduledFrom', localDay(from).toISOString())
  if (to) {
    // Календарный день может длиться 23 или 25 часов. Сервер включает обе границы
    // и хранит микросекунды, поэтому берём последнюю микросекунду выбранного дня.
    const end = localDay(to)
    end.setDate(end.getDate() + 1)
    end.setHours(0, 0, 0, -1)
    query.set('scheduledTo', end.toISOString().replace('.999Z', '.999999Z'))
  }
  return query
}
