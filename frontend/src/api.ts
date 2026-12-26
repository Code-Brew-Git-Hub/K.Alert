export type Page<T> = {items:T[], totalCount:number, page:number, pageSize:number}
type Method = 'GET'|'POST'|'PUT'|'PATCH'|'DELETE'
type Problem = {code?:string, message?:string, errors?:Record<string,string[]>, traceId?:string}

export class ApiError extends Error {
  constructor(public status:number, public problem:Problem = {}) {
    super(problem.message || 'Ошибка соединения')
  }
  get kind(){
    if(this.status === 401) return 'session'
    if(this.status === 403) return this.problem.code === 'csrf_validation_failed' ? 'csrf' : 'forbidden'
    if(this.status === 409) return 'conflict'
    return this.status === 0 ? 'network' : 'server'
  }
}

let csrf:Promise<string>|undefined
export function token(){
  return csrf ??= request<{csrfToken:string}>('/auth/csrf').then(data=>{
    if(!data?.csrfToken) throw new ApiError(502)
    return data.csrfToken
  }).catch(error=>{csrf=undefined;throw error})
}

export async function request<T>(path:string,method:Method='GET',body?:unknown,signal?:AbortSignal):Promise<T>{
  const headers:Record<string,string> = {}
  if(body!==undefined) headers['Content-Type']='application/json'
  if(method!=='GET') headers['X-CSRF-Token']=await token()
  let response:Response
  try {
    response=await fetch('/api/v1'+path,{
      method,headers,body:JSON.stringify(body),credentials:'same-origin',cache:'no-store',
      signal:AbortSignal.any([AbortSignal.timeout(15000),...(signal?[signal]:[])])
    })
  } catch {
    signal?.throwIfAborted()
    throw new ApiError(0)
  }
  const value=response.status===204 ? undefined : await response.json().catch(()=>null)
  if(!response.ok){
    if(value?.code==='csrf_validation_failed'||response.status===401) csrf=undefined
    throw new ApiError(response.status,value??{})
  }
  if(response.status!==204 && (!value || !('data' in value))) throw new ApiError(502)
  if(method==='POST' && ['/auth/login','/auth/register','/auth/logout'].includes(path)){
    csrf=undefined
    // A failed refresh must not cause a successful write to be repeated.
    await token().catch(()=>undefined)
  }
  return value?.data
}

// Each mounted view owns its controller. Ignore stale results even if transport ignores abort.
export function latest<T>(load:(signal:AbortSignal)=>Promise<T>, done:(data:T)=>void, fail:(error:unknown)=>void){
  const controller=new AbortController()
  load(controller.signal).then(result=>{
    if(!controller.signal.aborted) done(result)
  },error=>{
    if(!controller.signal.aborted) fail(error)
  })
  return ()=>controller.abort()
}
