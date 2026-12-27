import {CreateTeam} from './Teams'
import {Session, Login} from './Session'
import '@fontsource-variable/inter'

import {useState} from 'react'
import {createRoot} from 'react-dom/client'
import {BrowserRouter, Routes, Route, Link, NavLink, useParams, useNavigate} from 'react-router'
import {Button, Modal} from '@skbkontur/react-ui'
import {teams, paths, sections, reminders} from './demo'
import {State} from './State'
import './style.css'

const icon = (id:string) => <img alt="" src={'/'+id+'.svg'}/>
function Header({name}:{name?:string}) {
  return <header><Link className="brand" to="/demo"><i>{icon('588-0')}</i>K.Alert</Link>
    {name && <><Link to="/demo">Мои команды</Link> <span className="slash">/</span> {name}</>}
    <span className="avatar">ДМ</span> Дмитрий
    {name && <Link aria-label="К командам" to="/demo">{icon('627-1')}</Link>}
  </header>
}

function Home(){
  const [list,setList]=useState<typeof teams>(()=>JSON.parse(sessionStorage.getItem('demoTeams')??'null')??teams)
  const [open,show]=useState(false)
  async function create(name:string){
    const updated=[...list,{id:String(list.length),name,role:'Владелец',description:'Демо'}]
    sessionStorage.setItem('demoTeams',JSON.stringify(updated))
    setList(updated)
    show(false)
  }
  return <><Header/><main className="home">
    <div className="row"><div><h1>Мои команды</h1>Выберите команду, чтобы управлять её напоминаниями.</div>
    <button className="primary" onClick={()=>show(true)}>{icon('588-1')}Создать команду</button></div>
    <div className="cards">{list.map(t=><Link className="card" key={t.id} to={'/demo/teams/'+t.id+'/reminders'} state={t}>
      <i>{icon('588-2')}</i><h2>{t.name}</h2>{t.description}
      <footer><small>{t.role}</small>{icon('588-3')}</footer></Link>)}</div>
    {open && <CreateTeam close={()=>show(false)} save={create}/>} 
  </main></>
}

function List({platform}:{platform:boolean}){
  const [query,search]=useState('')
  const [tab,select]=useState(0)
  const [detail,view]=useState<string[]>()
  const rows=reminders.filter(([title,,,status])=>platform && title.toLowerCase().includes(query.trim().toLowerCase()) && (!tab || status===(tab===1?'Активно':'На паузе')))
  return <>
    <div className="tabs">{['Все','Активные','На паузе'].map((t,i)=><button key={t} aria-pressed={tab===i} onClick={()=>select(i)}>{t}</button>)}</div>
    <label className="search">Поиск<input placeholder="Найти напоминание" value={query} onChange={e=>search(e.target.value)}/>{icon('627-8')}</label>
    {!rows.length?<State title={platform?'Ничего не найдено':'Напоминаний пока нет'}/>:
    <table><thead><tr><th>Название и расписание</th><th>Ближайшее срабатывание</th><th>Статус</th><th/></tr></thead>
    <tbody>{rows.map(r=><tr key={r[0]}><td><button onClick={()=>view(r)}>{r[0]}</button><div>{r[1]}</div></td>
      <td>{r[2]}{r[2]!=='—' && <div>Екатеринбург, UTC+5</div>}</td>
      <td><small className={r[3]==='Активно'?'active':'paused'}>{r[3]}</small></td>
      <td><button onClick={()=>view(r)}>Открыть</button></td></tr>)}</tbody></table>}
    <p>Время каждого напоминания указано в его часовом поясе.</p>
    {detail && <Modal onClose={()=>view(undefined)}><Modal.Header>{detail[0]}</Modal.Header><Modal.Body>{detail.slice(1).join(' · ')}</Modal.Body></Modal>}
  </>
}

function Missing(){
  return <><Header/><main><State title="Страница недоступна"/><Link to="/demo">Мои команды</Link></main></>
}
function Confirm({title, onClose, onConfirm}:{title:string,onClose:()=>void,onConfirm:()=>void}){
  return <Modal onClose={onClose}>
    <Modal.Header>{title}</Modal.Header>
    <Modal.Body>В демоверсии вы вернётесь к списку команд. Состав команды не изменится.</Modal.Body>
    <Modal.Footer><Button use="primary" onClick={onConfirm}>Выйти</Button> <Button onClick={onClose}>Отмена</Button></Modal.Footer>
  </Modal>
}
function Team(){
  const navigate=useNavigate()
  const [dialog,setDialog]=useState('')
  const {id,page}=useParams()
  const team=teams.find(t=>t.id===id) ?? JSON.parse(sessionStorage.getItem('demoTeams')??'[]').find((t:typeof teams[number])=>t.id===id)
  const index=paths.indexOf(page??'')
  if(!team || index<0)return <Missing/>
  return <><Header name={team.name}/><div className="layout"><aside>
    <Link className="switch" to="/demo">{icon('627-2')}<strong>{team.name}</strong><div>{team.role} команды</div></Link>
    {sections.map((s,i)=><NavLink key={s} to={'/demo/teams/'+id+'/'+paths[i]}>{icon('627-'+(i+3))}{s}</NavLink>)}
    <button className="back" onClick={()=>setDialog('Выйти из команды?')}>Выйти из команды</button></aside>
    <main><div>{team.name}</div><div className="row"><div><h1>{sections[index]}</h1>
    {!index && <>Общее расписание команды «{team.name}».</>}</div>
    {!index && <button className="primary" onClick={()=>setDialog('Создать напоминание')}>{icon('627-7')}Создать напоминание</button>}</div>
    {!index?<List key={id} platform={id==='platform'}/>:<State title="Раздел в разработке"/>}
    {dialog === "Выйти из команды?" ? <Confirm title={dialog} onClose={()=>setDialog("")} onConfirm={()=>navigate("/demo")}/> : dialog && <Modal onClose={()=>setDialog('')}><Modal.Header>{dialog}</Modal.Header><Modal.Body>В демоверсии это действие пока недоступно.</Modal.Body><Modal.Footer><Button onClick={()=>setDialog('')}>Закрыть</Button></Modal.Footer></Modal>}
    </main></div></>
}
function Failure(){
  const navigate=useNavigate()
  return <><Header/><main><State title="Не удалось загрузить команды" retry={()=>navigate('/demo')}/></main></>
}
createRoot(document.getElementById('root')!).render(<BrowserRouter>
  <Routes>
    <Route path="/invitations/:token" element={<Session/>}/>
    <Route path="/" element={<Session/>}/><Route path="/login" element={<Login key="login"/>}/><Route path="/register" element={<Login key="register" register/>}/><Route path="/demo" element={<Home/>}/><Route path="/demo/teams/:id/:page" element={<Team/>}/><Route path="/teams/:id/:page" element={<Session/>}/>
    <Route path="/demo/error" element={<Failure/>}/><Route path="*" element={<Missing/>}/></Routes>
</BrowserRouter>)
