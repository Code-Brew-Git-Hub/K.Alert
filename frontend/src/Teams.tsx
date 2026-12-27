import {History} from './History'
import {Members, LeaveTeam} from './Members'
import {useCallback,useEffect,useRef,useState,type FormEvent} from 'react'
import {Link,NavLink,useLocation,useNavigate,useParams} from 'react-router'
import {ApiError,latest,request} from './api'
import {paths,sections} from './demo'
import {Reminders} from './Reminders'
import {Channels} from './Channels'
import {State} from './State'
import './teams.css'

type Team={id:string,name:string,currentUserRole:'Owner'|'Member'}
const role=(team:Team)=>team.currentUserRole==='Owner'?'Владелец':'Участник'

export function CreateTeam({close,save}:{close:()=>void,save:(name:string)=>Promise<void>}){
  const dialog=useRef<HTMLDialogElement>(null)
  const [busy,wait]=useState(false)
  const [error,warn]=useState('')
  useEffect(()=>{
    const node=dialog.current!
    node.showModal()
    return ()=>node.close()
  },[])
  async function submit(event:FormEvent<HTMLFormElement>){
    event.preventDefault()
    if(busy)return
    const name=String(new FormData(event.currentTarget).get('name')??'').trim()
    if(!name)return warn('Введите название команды')
    if(name.length>100)return warn('Не больше 100 символов')
    wait(true)
    try{await save(name)}
    catch(e){
      warn(e instanceof ApiError && e.problem.message || 'Не удалось подтвердить создание. Проверьте список команд.')
      wait(false)
    }
  }
  return <dialog className="createTeam" ref={dialog} aria-labelledby="createTitle"
    onCancel={event=>{event.preventDefault();if(!busy)close()}}>
    <form onSubmit={submit}>
      <h2 id="createTitle">Создать команду</h2>
      <button className="dismiss" type="button" aria-label="Закрыть" onClick={close} disabled={busy}>×</button>
      <label htmlFor="teamName">Название команды</label>
      <input id="teamName" name="name" disabled={busy} placeholder="Например, Платформа"
        aria-invalid={!!error} aria-describedby="teamHint" onChange={()=>warn('')}/>
      {error && <div role="alert">{error}</div>}
      <p id="teamHint">Вы станете владельцем новой команды.</p>
      <div className="actions">
        <button className="primary" disabled={busy}>{busy?'Создаём…':'Создать'}</button>
        <button type="button" disabled={busy} onClick={close}>Отмена</button>
      </div>
    </form>
  </dialog>
}

export function Teams({userId}:{userId:string}){
  const {id,page}=useParams()
  const navigate=useNavigate()
  const location=useLocation()
  const [items,set]=useState<Team[]>()
  const [error,warn]=useState('')
  const [attempt,retry]=useState(0)
  const [open,show]=useState(false)
  const [leaving, setLeaving] = useState(false)
  const refreshTeam = useCallback(() => retry(count => count + 1), [])
  useEffect(() => {
    if (!id) return
    window.addEventListener('focus', refreshTeam)
    return () => window.removeEventListener('focus', refreshTeam)
  }, [id, refreshTeam])
  const section=paths.indexOf(page??'')
  const from=location.pathname
  useEffect(()=>latest(async signal=>{
    if(id)return [await request<Team>('/teams/'+encodeURIComponent(id),'GET',undefined,signal)]
    return (await request<{items:Team[]}>('/teams','GET',undefined,signal)).items
  },data => {
    warn('')
    set(data)
  },e=>{
    if(e instanceof ApiError && e.status===401)navigate('/login',{replace:true,state:{from}})
    else warn(e instanceof ApiError && [400,403,404].includes(e.status)?'Команда недоступна':'Не удалось загрузить команды')
  }),[id,attempt,navigate,from])
  async function save(name:string){
    try{
      const team=await request<Team>('/teams','POST',{name})
      navigate('/teams/'+team.id+'/reminders')
    }catch(e){
      if(e instanceof ApiError && e.status===401)navigate('/login',{replace:true,state:{from}})
      else throw e
    }
  }
  if(error || (id && section<0))return <main><State title={error||'Страница недоступна'}
    retry={error==='Не удалось загрузить команды'?()=>{warn('');retry(attempt+1)}:undefined}/><Link to="/">Мои команды</Link></main>
  if(!items)return <main><State title="Загружаем команды…"/></main>
  if(id){
    const team=items[0]
    const owner = team.currentUserRole === 'Owner'
    function renderSection() {
      switch (page) {
        case 'members':
          return <Members key={team.currentUserRole} teamId={team.id} owner={owner}
            userId={userId} leave={() => setLeaving(true)} refreshTeam={refreshTeam}/>
        case 'reminders':
          return <Reminders userId={userId} owner={owner} id={team.id} team={team.name}/>
        case 'history':
          return <History key={team.id} teamId={team.id}/>
        case 'channels':
          return <Channels key={team.currentUserRole} id={team.id} owner={owner}/>
        default:
          return <>
            <div className="row"><div><h1>{sections[section]}</h1></div></div>
            <State title="Раздел в разработке"/><Link to="/">Мои команды</Link>
          </>
      }
    }
    return <div className="layout"><aside>
      <Link className="switch liveSwitch" to="/"><img alt="" src="/627-2.svg"/><strong>{team.name}</strong><div>{role(team)} команды</div></Link>
      {paths.map((path,i)=><NavLink key={path} to={'/teams/'+team.id+'/'+path}><img alt="" src={'/627-'+(i+3)+'.svg'}/>{sections[i]}</NavLink>)}
      <button className="back" onClick={() => setLeaving(true)}>Выйти из команды</button>
    </aside>
    <main><div>{team.name}</div>{renderSection()}</main>
    {leaving && <LeaveTeam teamId={team.id} name={team.name} close={() => setLeaving(false)}/>}
    </div>
  }
  const button=<button className="primary" onClick={()=>show(true)}><img alt="" src="/588-1.svg"/>Создать команду</button>
  return <main className="home">
    {items.length===0?<><h1>Мои команды</h1><section className="emptyTeams">
      <img alt="" src="/588-2.svg"/><h2>Начните со своей команды</h2>
      <p>Создайте команду или откройте приглашение коллеги.</p>{button}
    </section></>:<>
      <div className="row"><div><h1>Мои команды</h1>Выберите команду, чтобы управлять её напоминаниями.</div>{button}</div>
      <div className="cards">{items.map(team=><Link className="card" key={team.id} to={'/teams/'+team.id+'/reminders'}>
        <i><img alt="" src="/588-2.svg"/></i><h2>{team.name}</h2>
        <footer><small>{role(team)}</small><img alt="" src="/588-3.svg"/></footer></Link>)}</div>
    </>}
    {open && <CreateTeam close={()=>show(false)} save={save}/>}
  </main>
}
