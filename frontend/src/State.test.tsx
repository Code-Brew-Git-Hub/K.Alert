import {test, expect} from 'vitest'
import {renderToStaticMarkup} from 'react-dom/server'
import {State} from './State'
test('Повтор доступен при ошибке, но не для пустого списка', () => {
  expect(renderToStaticMarkup(<State title="Ошибка" retry={()=>{}}/>)).toContain('Повторить загрузку')
  expect(renderToStaticMarkup(<State title="Пусто"/>)).not.toContain('button')
})
