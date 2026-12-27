import {describe, expect, it} from 'vitest'
import {historyQuery, lastMonth} from './historyModel'

function bounds(from: string, to: string) {
  return historyQuery(new URLSearchParams({from, to}))
}

describe('Календарные границы истории', () => {
  it('включает сегодняшний день и ещё 29 дат', () => {
    expect(lastMonth(new Date(2024, 2, 1))).toEqual({from: '2024-02-01', to: '2024-03-01'})
  })
  it('оставляет границы необязательными', () => {
    expect(bounds('', '').has('scheduledFrom')).toBe(false)
    expect(bounds('2026-03-01', '').has('scheduledTo')).toBe(false)
    expect(bounds('', '2026-03-01').has('scheduledFrom')).toBe(false)
  })
  it('отклоняет ошибочные даты', () => {
    expect(() => bounds('2026-02-29', '')).toThrow()
    expect(() => bounds('2026-03-01', '2026-02-28')).toThrow()
  })
  it.each(['2026-03-29', '2026-10-25', '2024-02-29'])('включает день %s до последней микросекунды', date => {
    const query = bounds(date, date)
    const midnight = new Date(date + 'T00:00:00')
    expect(query.get('scheduledFrom')).toBe(midnight.toISOString())
    const last = new Date(date + 'T23:59:59.999')
    expect(query.get('scheduledTo')).toBe(last.toISOString().replace('999Z', '999999Z'))
  })
  it('передаёт серверу только поддерживаемые фильтры', () => {
    const params = new URLSearchParams('reminderId=abc&status=Blocked&page=2')
    expect(Object.fromEntries(historyQuery(params))).toEqual({page: '2', pageSize: '20', reminderId: 'abc'})
  })
})
