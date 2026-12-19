import {build} from 'esbuild'
import {copyFileSync} from 'node:fs'
const outdir='../Api/wwwroot'
await build({entryPoints:['main.ts'],outdir,minify:true,bundle:true,loader:{'.html':'text'},define:{ngDevMode:'false'}})
copyFileSync('index.html',outdir+'/index.html')
