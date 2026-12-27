import {useEffect, useState} from 'react'
import {Navigate, useLocation} from 'react-router'
import {ApiError, latest, request} from './api'
import {State} from './State'

export function useHistoryData<T>(path: string) {
  const [result, setResult] = useState<{path: string, data?: T, error?: unknown}>()
  const [attempt, setAttempt] = useState(0)
  useEffect(() => {
    if (!path) return
    return latest(signal => request<T>(path, 'GET', undefined, signal),
      data => setResult({path, data}), error => setResult({path, error}))
  }, [path, attempt])
  function reload() {
    setResult(undefined)
    setAttempt(value => value + 1)
  }
  const current = result?.path === path ? result : undefined
  return {data: current?.data, error: current?.error, reload}
}

export function Loading({error, reload}: {error?: unknown, reload: () => void}) {
  const location = useLocation()
  if (!error) return <State title="Загружаем историю…"/>
  if (error instanceof ApiError) {
    if (error.status === 401) return <Navigate replace to="/login" state={{from: location.pathname + location.search}}/>
    if (error.problem.code === 'occurrence_not_found') return <State title="Срабатывание не найдено или срок хранения истёк"/>
    if (error.status === 400) return <State title="Проверьте параметры истории"/>
    if ([403, 404].includes(error.status)) return <State title="История недоступна" retry={reload}/>
  }
  return <State title="Не удалось загрузить историю" retry={reload}/>
}
