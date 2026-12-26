import {test,expect} from 'vitest'
import {preview,frequency,firstInstant} from './schedule'
const base={startLocalDate:'2032-01-31',localTime:'15:00',timeZoneId:'Asia/Yekaterinburg',repeatUnit:'Day',repeatInterval:'1',endLocalDate:''}
const dates=(changes:Partial<typeof base>)=>preview({...base,...changes},0).dates
test('inclusive end tomorrow',()=>{
  expect(dates({endLocalDate:'2032-02-01'})).toHaveLength(2)
  expect(dates({endLocalDate:'2032-02-01',repeatUnit:'Week'})).toHaveLength(1)
  expect(dates({repeatUnit:'None'})).toHaveLength(1)
})
test('month and leap year keep original day',()=>{
  const months=dates({repeatUnit:'Month'})
  expect(months[1]).toContain('29 февраля')
  expect(months[2]).toContain('31 марта')
  expect(dates({startLocalDate:'2032-02-29',repeatUnit:'Year'})[1]).toContain('28 февраля')
  expect(dates({startLocalDate:'2032-02-29',repeatUnit:'Year',repeatInterval:'4'})[1]).toContain('29 февраля')
})
test('interval, invalid dates and past',()=>{
  expect(dates({repeatUnit:'Week',repeatInterval:'2'})[1]).toContain('14 февраля')
  expect(dates({repeatInterval:'0'})).toHaveLength(0)
  expect(dates({endLocalDate:'2030-01-01'})).toHaveLength(0)
  expect(preview(base,Date.UTC(2032,0,31,10)).dates).toHaveLength(0)
  expect(frequency('Week',2)).toBe('Каждые 2 недели')
  expect(frequency('Week',11)).toBe('Каждые 11 недель')
  expect(frequency('Year',21)).toBe('Раз в 21 год')
})
test('DST gap and first fold occurrence',()=>{
  expect(firstInstant('2026-03-29','02:30','Europe/Berlin')).toBe(Date.UTC(2026,2,29,1,30))
  expect(firstInstant('2026-10-25','02:30','Europe/Berlin')).toBe(Date.UTC(2026,9,25,0,30))
})
