import {chromium} from 'playwright-core'
import assert from 'node:assert/strict'
import {preview} from 'vite'
const server=await preview({preview:{host:'127.0.0.1',port:4173,strictPort:false}})
let browser
try {
  browser=await chromium.launch({channel:'chrome'})
  const page=await browser.newPage({viewport:{width:1440,height:900}})
  page.setDefaultTimeout(5000)
  const errors=[]
  page.on('pageerror',error=>errors.push(error.message))
  const go=path=>page.goto(server.resolvedUrls.local[0]+path.slice(1))
  const click=text=>page.getByText(text,{exact:true}).first().click()
  const checkImages=async()=>{
    await page.waitForFunction(()=>[...document.images].every(img=>img.complete && img.naturalWidth && img.width && img.height))
    assert(await page.evaluate(()=>document.body.scrollWidth<=innerWidth))
  }
  await go('/demo')
  await page.locator('.card').first().waitFor()
  await checkImages()
  await click('Платформа')
  await page.reload()
  await page.locator('tbody').waitFor()
  await checkImages()
  assert.equal(await page.locator('tbody tr').count(),3)
  await click('На паузе')
  assert.equal(await page.locator('tbody tr').count(),1)
  await page.getByPlaceholder('Найти напоминание').fill('нет совпадений')
  await page.getByText('Ничего не найдено').waitFor()
  await click('Участники')
  await page.getByText('Раздел в разработке').waitFor()
  await go('/demo/teams/brew/reminders')
  await page.getByText('Напоминаний пока нет').waitFor()
  await click('Выйти из команды')
  await click('Отмена')
  await page.getByText('Выйти из команды?',{exact:true}).waitFor({state:'hidden'})
  await click('Выйти из команды')
  await click('Выйти')
  await page.locator('.card').first().waitFor()
  await go('/missing')
  await page.getByText('Страница недоступна').waitFor()
  await go('/demo/error')
  await click('Повторить загрузку')
  await click('Создать команду')
  await click('Создать')
  await page.getByText('Введите название команды').waitFor()
  await page.locator('input').first().fill('Тест')
  await click('Создать')
  await click('Тест')
  await page.reload()
  await page.getByText('Напоминаний пока нет').waitFor()
  assert.deepEqual(errors,[])
  console.log('Chrome OK')
} finally {
  await browser?.close()
  server.httpServer.close()
}





