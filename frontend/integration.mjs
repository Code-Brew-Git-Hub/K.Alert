import {chromium} from 'playwright-core'
import assert from 'node:assert/strict'
const interactive=process.argv.includes('--open')
const browser=await chromium.launch({headless:!interactive,channel:'chrome'})
try {
  const page=await browser.newPage()
  page.setDefaultTimeout(8000)
  const base='https://localhost:5173'
  if(interactive){
    await page.goto(base)
    await page.waitForEvent('close',{timeout:0})
  } else {
  const statuses=[]
  page.on('response',r=>{if(r.url().includes('/api/v1/')) statuses.push(r.status())})
  await page.goto(base)
  await page.waitForURL(base+'/login')
  await page.waitForLoadState('networkidle')
  assert.deepEqual(statuses,[200,401])
  const cookie=(await page.context().cookies()).find(c=>c.name==='__Host-kalert-csrf')
  assert(cookie?.secure && cookie.httpOnly)
  const result=await page.evaluate(async()=>{
    const api=await import('/src/api.ts')
    const bare=await fetch('/api/v1/auth/logout',{method:'POST'})
    await api.request('/auth/logout','POST')
    return bare.status
  })
  assert.equal(result,403)
  assert.deepEqual(statuses.slice(-2),[204,200])
  await page.route('**/api/v1/auth/csrf',r=>r.abort(),{times:1})
  await page.goto(base)
  await page.getByText('Повторить загрузку').click()
  await page.waitForURL(base+'/login')
  console.log('Chrome HTTPS, cookie, CSRF, guest, logout, retry OK',statuses)
  }
}finally{await browser.close()}


