import {createServer} from 'vite'
import {Agent} from 'node:https'
import {readFileSync} from 'node:fs'

// Receive TLS material through stdin only, never through VITE_* or a file in the project.
const {cert,key,ca}=JSON.parse(readFileSync(0,'utf8').replace(/^\uFEFF/,''))
const vite=await createServer({server:{
  host:'127.0.0.1',port:5173,strictPort:true,
  https:{cert,key},proxy:{
    '^/api/v1/':{target:'https://localhost:8081',changeOrigin:true,secure:true,agent:new Agent({ca,family:4})}
  }
}})
await vite.listen()
console.log('https://localhost:5173')
