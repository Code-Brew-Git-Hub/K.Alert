import {useEffect, useState} from 'react'
import {Link, useSearchParams} from 'react-router'
import {latest, request, type Page} from './api'
import {State} from './State'
import {historyQuery, lastMonth, localTime, outcome, type Occurrence} from './historyModel'
import {DeliveryResult} from './DeliveryResult'
import {Loading, useHistoryData} from './HistoryData'
import './history.css'

type Choice = {id: string, title: string}

function ReminderFilter({base, selected, change, items}: {
  base: string, selected: string, change: (id: string) => void, items: Occurrence[]
}) {
  const pageSize = 100
  const [choices, setChoices] = useState<Choice[]>([])
  const [failed, setFailed] = useState(false)
  const [attempt, retry] = useState(0)
  useEffect(() => latest(async signal => {
    const all: Choice[] = []
    let page = 1
    while (true) {
      const result = await request<Page<Choice>>(base + '/reminders?page=' + page + '&pageSize=' + pageSize, 'GET', undefined, signal)
      all.push(...result.items.map(({id, title}) => ({id, title})))
      if (!result.items.length || all.length >= result.totalCount) return all
      page++
    }
  }, setChoices, () => setFailed(true)), [base, pageSize, attempt])

  // Удалённых напоминаний в обычном справочнике нет. Их ID берём из истории.
  // При F5 с выбранным фильтром запрашиваем также последние события всей команды.
  // Запоминаем только названия из просмотренных страниц, пока открыт список.
  const recent = useHistoryData<Page<Occurrence>>(base + '/occurrences?page=1&pageSize=100')
  const [seen, setSeen] = useState(new Map<string, string>())
  useEffect(() => {
    if (!items.length) return
    setSeen(previous => {
      const next = new Map(previous)
      for (const item of items) {
        if (!next.has(item.reminderId)) next.set(item.reminderId, item.titleSnapshot)
      }
      return next
    })
  }, [items])
  const names = new Map(choices.map(choice => [choice.id, choice.title]))
  for (const item of recent.data?.items ?? []) {
    if (!names.has(item.reminderId)) names.set(item.reminderId, item.titleSnapshot)
  }
  for (const [id, title] of seen) {
    if (!names.has(id)) names.set(id, title)
  }
  for (const item of items) {
    if (!names.has(item.reminderId)) names.set(item.reminderId, item.titleSnapshot)
  }
  if (selected && !names.has(selected)) names.set(selected, 'Выбранное напоминание')
  function retryChoices() {
    setFailed(false)
    retry(attempt + 1)
  }
  return <div><label>Напоминание
    <select value={selected} onChange={event => change(event.target.value)}>
      <option value="">Все напоминания</option>
      {Array.from(names, ([id, title]) => <option key={id} value={id}>{title}</option>)}
    </select>
  </label>
  {failed && <button onClick={retryChoices}>Повторить загрузку напоминаний</button>}</div>
}

function OccurrenceTable({items, base, filters}: {
  items: Occurrence[], base: string, filters: URLSearchParams
}) {
  return <table className="historyTable"><thead><tr>
    <th>Напоминание</th><th>Запланировано</th><th>Результат</th><th aria-label="Действие"/>
  </tr></thead><tbody>{items.map(item => {
    const detail = new URLSearchParams(filters)
    detail.set('occurrence', item.id)
    const single = new URLSearchParams(filters)
    single.set('reminderId', item.reminderId)
    single.delete('page')
    const counts = item.deliverySummary
    return <tr key={item.id}>
      <td><Link to={base + '?' + single}>{item.titleSnapshot}</Link>
        <div className="snapshot">{item.textSnapshot}</div></td>
      <td>{localTime(item.scheduledAt)}</td>
      <td><small className={item.isFullyDelivered ? 'active' : 'paused'}>{outcome(item)}</small>
        {!item.isSkipped && <div>Доставлено в {counts.sentCount} из {counts.totalCount}</div>}
        {counts.sentCount > 0 && counts.blockedCount > 0 && <div className="attention">Требует вмешательства</div>}
      </td>
      <td><Link to={base + '?' + detail}>Подробнее</Link></td>
    </tr>
  })}</tbody></table>
}

export function RecentHistory({teamId, reminderId}: {teamId: string, reminderId: string}) {
  const team = '/teams/' + teamId
  const filters = new URLSearchParams({reminderId, period: 'all'})
  const result = useHistoryData<Page<Occurrence>>(team + '/occurrences?' + historyQuery(filters, 3))
  return <section className="history recent">
    <div className="historyHeading"><h2>Последние срабатывания</h2>
      <Link to={team + '/history?' + filters}>Вся история напоминания</Link></div>
    {!result.data && <Loading {...result}/>}
    {result.data?.items.length === 0 && <p>Срабатываний пока нет.</p>}
    {!!result.data?.items.length && <OccurrenceTable items={result.data.items} base={team + '/history'} filters={filters}/>}
  </section>
}

export function History({teamId}: {teamId: string}) {
  const [params, change] = useSearchParams()
  const team = '/teams/' + teamId
  const base = team + '/history'
  const filters = new URLSearchParams(params)
  const occurrence = filters.get('occurrence')
  filters.delete('occurrence')
  if (filters.get('period') === 'month' || (!filters.has('period') && !filters.has('from') && !filters.has('to'))) {
    const dates = lastMonth()
    filters.set('from', dates.from)
    filters.set('to', dates.to)
    filters.set('period', 'month')
  }
  const back = base + '?' + filters
  if (occurrence) {
    const safeId = /^[a-f0-9-]+$/i.test(occurrence) ? occurrence : 'invalid'
    return <DeliveryResult key={occurrence} team={team} id={safeId} back={back}/>
  }
  return <HistoryList {...{team, base, filters}} change={change}/>
}

function HistoryList({team, base, filters, change}: {
  team: string, base: string, filters: URLSearchParams, change: (value: URLSearchParams) => void
}) {
  let path = ''
  let problem = ''
  try {
    path = team + '/occurrences?' + historyQuery(filters)
  } catch (error) {
    problem = (error as Error).message
  }
  const result = useHistoryData<Page<Occurrence>>(path)
  const list = result.data
  const pages = list ? Math.ceil(list.totalCount / list.pageSize) : 0
  function update(key: string, value: string) {
    const next = new URLSearchParams(filters)
    if (key !== 'page') next.delete('page')
    if (key === 'period') {
      next.delete('from')
      next.delete('to')
      if (value === 'month') {
        next.delete('period')
        change(next)
        return
      }
    }
    if (value) next.set(key, value)
    else next.delete(key)
    change(next)
  }
  const period = filters.get('period') ?? 'custom'
  return <section className="history">
    <h1>История доставок</h1>
    <div className="remHint">Результат каждого срабатывания и отправки в Telegram.</div>
    <div className="historyFilters">
      <ReminderFilter base={team} selected={filters.get('reminderId') ?? ''} items={list?.items ?? []}
        change={id => update('reminderId', id)}/>
      <label>Период<select value={period} onChange={event => update('period', event.target.value)}>
        <option value="month">Последние 30 дней</option><option value="all">За всё время</option>
        <option value="custom">Выбрать даты</option>
      </select></label>
      {period === 'custom' && <>
        <label>С<input type="date" value={filters.get('from') ?? ''} onChange={event => update('from', event.target.value)}/></label>
        <label>По включительно<input type="date" value={filters.get('to') ?? ''} onChange={event => update('to', event.target.value)}/></label>
      </>}
      <button onClick={result.reload}>Обновить</button>
    </div>
    {filters.has('reminderId') && <p className="remHint">В таблице указано название напоминания на момент срабатывания.</p>}
    {problem && <p role="alert">{problem}</p>}
    {!problem && !list && <Loading {...result}/>}
    {list && !list.items.length && <State title={list.totalCount ? 'Страница пуста' : 'Срабатываний по этим условиям нет'}/>}
    {list && !!list.items.length && <OccurrenceTable items={list.items} base={base} filters={filters}/>}
    {list && list.page > pages && list.page > 1 && <button onClick={() => update('page', '1')}>На первую страницу</button>}
    {list && pages > 1 && list.page <= pages && <nav className="remBar" aria-label="Страницы">
      <button disabled={list.page === 1} onClick={() => update('page', String(list.page - 1))}>Назад</button>
      Страница {list.page} из {pages}
      <button disabled={list.page === pages} onClick={() => update('page', String(list.page + 1))}>Далее</button>
    </nav>}
    <p className="remHint">Даты и время в вашем часовом поясе ({Intl.DateTimeFormat().resolvedOptions().timeZone}).
      Завершённая история хранится 90 дней. Незавершённые доставки сохраняются до завершения.</p>
    <Link to={base + '?period=all'}>Показать всю историю команды</Link>
  </section>
}
