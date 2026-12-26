import {test,expect,vi} from 'vitest'
import {request,latest,ApiError,type Page} from './api'

test('late response cannot replace the next team',async()=>{
  const results:string[]=[]
  let release!:(name:string)=>void
  const stop=latest<string>(()=>new Promise(resolve=>{release=resolve}),v=>results.push(v),vi.fn())
  stop()
  latest(async()=> 'second',v=>results.push(v),vi.fn())
  release('first')
  await Promise.resolve()
  expect(results).toEqual(['second'])
})

test('pages, CSRF, session changes, errors, no automatic write retries',async()=>{
  let generation=0
  const fetcher=vi.fn(async(url:string,options:RequestInit)=>{
    expect(options.credentials).toBe('same-origin')
    if(url.endsWith('/csrf')) return Response.json({data:{csrfToken:String(++generation)}})
    if(url.endsWith('/list')) return Response.json({data:{items:[1],totalCount:8}})
    if(url.endsWith('/bad')) return Response.json({code:'version_conflict',errors:{name:['error']},message:'Conflict',traceId:'test'},{status:409})
    return new Response(null,{status:204})
  })
  vi.stubGlobal('fetch',fetcher)
  try {
    expect(await request<Page<number>>('/list')).toMatchObject({items:[1],totalCount:8})
    for(const action of ['register','logout','login']){
      expect(await request('/auth/'+action,'POST')).toBeUndefined()
    }
    expect(generation).toBe(4)
    for(const method of ['PATCH','PUT','DELETE'] as const) await request('/record',method)
    for(const [,options] of fetcher.mock.calls.filter(([,o])=>o.method!=='GET')){
      expect(options.headers).toHaveProperty('X-CSRF-Token')
    }
    const before=fetcher.mock.calls.length
    await expect(request('/bad','PATCH')).rejects.toMatchObject({kind:'conflict',problem:{traceId:'test',errors:{name:['error']}}})
    expect(fetcher.mock.calls.length).toBe(before+1)
    expect(new ApiError(403,{code:'csrf_validation_failed'}).kind).toBe('csrf')
    expect(new ApiError(403).kind).toBe('forbidden')
    expect(new ApiError(401).kind).toBe('session')
  }finally{vi.unstubAllGlobals()}
})

