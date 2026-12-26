export function State({title, retry}: {title:string, retry?:()=>void}) {
  return <section className="state" role="status"><h2>{title}</h2>
    {retry && <button onClick={retry}>Повторить загрузку</button>}
  </section>
}
