// For ambiguous times choose the earlier instant. During a gap use the previous offset.
export function firstInstant(date:string,time:string,timeZone:string){
  const wall=Date.parse(date+'T'+time+'Z')
  const format=new Intl.DateTimeFormat('sv-SE',{timeZone,dateStyle:'short',timeStyle:'medium',hourCycle:'h23'})
  function local(ms:number){
    return Date.parse(format.format(ms).replace(' ','T')+'Z')
  }
  const options=[wall-86400000,wall+86400000].map(t=>wall-(local(t)-t))
  return Math.min(...options.filter(t=>local(t)>=wall))
}


const periods:Record<string,string[]>={
  Day:['Каждый день','день','дня','дней'],
  Week:['Каждую неделю','неделю','недели','недель'],
  Month:['Каждый месяц','месяц','месяца','месяцев'],
  Year:['Каждый год','год','года','лет']
}
export function frequency(unit:string,n:number){
  if(unit==='None')return 'Один раз'
  const words=periods[unit]
  if(!words||!Number.isInteger(n)||n<1||n>2147483647)return ''
  if(n===1)return words[0]
  const last=n%10
  const form=n%100>=11 && n%100<=14?3:last===1?1:last>=2 && last<=4?2:3
  return (form===1?'Раз в ':'Каждые ')+n+' '+words[form]
}

type Schedule={startLocalDate:string,localTime:string,timeZoneId:string,repeatUnit:string,repeatInterval:string,endLocalDate:string}
export function preview(s:Schedule,now=Date.now()){
  const {startLocalDate:start,localTime:time,timeZoneId:zone,repeatUnit:unit,endLocalDate:end}=s
  const n=Number(s.repeatInterval)
  const dates:string[]=[]
  const empty=(hint:string)=>({hint,dates})
  if(!frequency(unit,n))return empty('Укажите целый интервал от 1.')
  if(start.length!==10||!time)return empty('Выберите дату и время, чтобы увидеть ближайшие срабатывания.')
  if(unit!=='None' && end && end<start)return empty('Дата окончания раньше начала.')
  const [year,month,day]=start.split('-').map(Number)
  const format=new Intl.DateTimeFormat('ru-RU',{timeZone:zone,day:'numeric',month:'long',year:'numeric',hour:'2-digit',minute:'2-digit'})
  let previous=0
  for(let i=0;i<4;i++){
    const d=new Date(start+'T00:00:00Z')
    const step=n*i
    if(unit==='Month'||unit==='Year'){
      // Anchor every occurrence to the original day, including leap day.
      d.setUTCFullYear(year+(unit==='Year'?step:0),month+(unit==='Month'?step:0),0)
      d.setUTCDate(Math.min(day,d.getUTCDate()))
    }else d.setUTCDate(day+step*(unit==='Week'?7:1))
    if(!Number.isFinite(d.getTime())||d.getUTCFullYear()>9999)break
    const date=d.toISOString().slice(0,10)
    if(unit!=='None' && end && date>end)break
    const instant=firstInstant(date,time,zone)
    if(!Number.isFinite(instant))break
    if(!i && instant<=now)return empty('Первое срабатывание должно быть в будущем.')
    if(instant!==previous)dates.push(format.format(instant))
    previous=instant
    if(unit==='None')break
  }
  const hint=dates.length===1 && unit!=='None'?'За выбранный период — только одно срабатывание.':dates.length>3?'Первые три срабатывания':'Предварительное расписание'
  return {hint,dates:dates.slice(0,3)}
}
