import {Invitation, validInvitationPath} from './Invitation'
import {Teams} from './Teams'
import {useEffect,useState,type FormEvent} from 'react'
import {Link,Navigate,useLocation,useNavigate} from 'react-router'
import {Button} from '@skbkontur/react-ui'
import {ApiError,latest,request,token} from './api'
import {State} from './State'
import './auth.css'

type User={id:string,displayName:string}
type Errors=Record<string,string>
function Brand(){
  return <Link className="brand" to="/"><i><img alt="" src="/588-0.svg"/></i>K.Alert</Link>
}

export function Session(){
  const [attempt,retry]=useState(0)
  const [user,setUser]=useState<User>()
  const [state,set]=useState('loading')
  const navigate=useNavigate()
  const location=useLocation()
  useEffect(()=>{
    function refresh(){retry(n=>n+1)}
    window.addEventListener('focus',refresh)
    const stop=latest(async signal=>{
      await token()
      return request<User>('/auth/me','GET',undefined,signal)
    },data=>{setUser(data);set('signed')},error=>{
      setUser(undefined)
      set(error instanceof ApiError && error.kind==='session'?'guest':'error')
    })
    return ()=>{stop();window.removeEventListener('focus',refresh)}
  },[attempt])
  async function logout(){
    set('busy')
    try {
      await request('/auth/logout','POST')
      sessionStorage.removeItem('demoTeams')
      setUser(undefined)
      navigate('/login',{replace:true})
    }catch{set('logoutError')}
  }
  const invitation = location.pathname.startsWith('/invitations/')
  if (invitation && (state === 'guest' || user)) {
    return <>
      <header><Brand/><span style={{marginLeft: 'auto'}}>{user?.displayName}</span></header>
      <Invitation key={location.pathname + user?.id} path={location.pathname} signedIn={!!user}/>
    </>
  }
  if(state==='guest') return <Navigate to="/login" replace state={{from:location.pathname+location.search}}/>
  if(state==='error') return <main><State title="Не удалось подключиться к серверу" retry={()=>{set('loading');retry(attempt+1)}}/></main>
  if(!user) return <main><State title="Проверяем подключение…"/></main>
  return <><header><Brand/><span style={{marginLeft:'auto'}}>{user.displayName}</span>
    <Button loading={state==='busy'} onClick={logout}>Выйти</Button></header>
    {state==='logoutError' && <p role="alert">Не удалось выйти. Попробуйте ещё раз.</p>}
    <Teams userId={user.id} key={user.id + location.pathname}/></>
}

function Field({name,label,error,hint,autoComplete,disabled}:{name:string,label:string,error?:string,hint?:string,autoComplete:string,disabled:boolean}){
  const [visible,toggle]=useState(false)
  const secret=autoComplete.includes('password')
  return <div className="field">
    <label htmlFor={name}>{label}</label>
    <div><input id={name} name={name} type={secret&&!visible?'password':name==='email'?'email':'text'}
      autoComplete={autoComplete} disabled={disabled} required aria-invalid={!!error} aria-describedby={name+'-hint'}/>
    {secret && <button type="button" aria-label={(visible?'Скрыть':'Показать')+' пароль'} aria-pressed={visible} onClick={()=>toggle(!visible)}>
      <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.6" aria-hidden="true">
        <path d="M2 12Q12 -2 22 12Q12 26 2 12Z"/><circle cx="12" cy="12" r="3"/>{visible&&<path d="M3 3L21 21"/>}
      </svg></button>}
    </div>
    <div id={name+'-hint'} role={error?'alert':undefined}>{error||hint}</div>
  </div>
}

export function Login({register=false}:{register?:boolean}){
  const navigate=useNavigate()
  const location=useLocation()
  const [errors,show]=useState<Errors>({})
  const [busy,wait]=useState(false)
  async function submit(event:FormEvent<HTMLFormElement>){
    event.preventDefault()
    if(busy)return
    const form=event.currentTarget
    const values=new FormData(form)
    const get=(key:string)=>String(values.get(key)??'').trim()
    const displayName=get('displayName'),email=get('email'),password=get('password')
    const issues:Errors={}
    if(register && (!displayName || displayName.length>100)) issues.displayName='Введите имя от 1 до 100 символов'
    if(email.length>254 || !/^[^\s@]+@[^\s@]+$/.test(email)) issues.email='Укажите корректную электронную почту'
    if(password.length<8 || password.length>128) issues.password='Пароль должен содержать от 8 до 128 символов'
    if(register && password!==get('repeat')) issues.repeat='Пароли не совпадают'
    show(issues)
    if(Object.keys(issues).length)return
    wait(true)
    try{
      await request(register?'/auth/register':'/auth/login','POST',register?{displayName,email,password}:{email,password})
      form.reset()
      const from=location.state?.from
      if (typeof from === 'string' && validInvitationPath(from)) {
        navigate(from, {replace: true})
        return
      }
      navigate(typeof from==='string' && /^\/(?:teams\/[\da-f-]+\/(?:reminders|members|channels|history))?(?:\?|$)/.test(from)?from:'/',{replace:true})
    }catch(error){
      const problem=error instanceof ApiError?error.problem:{}
      if(problem.code==='email_already_exists') show({email:'Этот email уже зарегистрирован'})
      else if(problem.code==='invalid_credentials') show({password:'Неверный email или пароль'})
      else {
        const fields:Errors={}
        for(const [key,messages] of Object.entries(problem.errors??{})){
          const field=['email','displayName','password'].find(name=>name.toLowerCase()===key.toLowerCase())
          if(field) fields[field]=Array.isArray(messages)?messages[0]:String(messages)
        }
        show(Object.keys(fields).length?fields:{form:problem.message||'Не удалось подключиться. Попробуйте ещё раз.'})
      }
    }finally{wait(false)}
  }
  return <div className="auth"><header><Brand/><Link to="/">Команды</Link></header>
    <main className="authLayout">
      <section className="intro"><div>
        <h1>Рабочие задачи.<br/>В памяти команды.</h1>
        <p>Общие напоминания с доставкой<br/>в Telegram-чаты вашей команды.</p>
        <article><strong><img alt="" src="/627-3.svg"/>Ротация сервисных секретов</strong>
          <p>25 ноября · 10:00 · Екатеринбург</p>
          <small className="active">Доставлено в 2 из 2 чатов</small>
          <div>Платформа · Раз в год</div>
        </article>
      </div></section>
      <section className="authPane"><form onSubmit={submit} noValidate>
        <h1>{register?'Создать аккаунт':'Вход в K.Alert'}</h1>
        <p>{register?'Уже есть аккаунт?':'Впервые здесь?'} <Link state={location.state} to={register?'/login':'/register'}>{register?'Войти':'Зарегистрироваться'}</Link></p>
        {register&&<Field name="displayName" label="Имя" autoComplete="name" disabled={busy} error={errors.displayName}/>}
        <Field name="email" label="Электронная почта" autoComplete="username" disabled={busy} error={errors.email}/>
        <Field name="password" label="Пароль" autoComplete={register?'new-password':'current-password'} disabled={busy} error={errors.password} hint={register?'От 8 до 128 символов':''}/>
        {register&&<Field name="repeat" label="Повторите пароль" autoComplete="new-password" disabled={busy} error={errors.repeat}/>}
        {errors.form&&<p role="alert">{errors.form}</p>}
        <button className="primary" type="submit" disabled={busy}>{busy?'Подождите…':register?'Зарегистрироваться':'Войти'}</button>
      </form><span>Сервис управления напоминаниями</span></section>
    </main></div>
}
