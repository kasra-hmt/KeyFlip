// Use a fresh browser profile with the 30-line local fixture. No chat is submitted.
const fs = require('node:fs');
const path = require('node:path');
const { spawn } = require('node:child_process');
const { pathToFileURL } = require('node:url');
const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));
const directory = fs.mkdtempSync(path.join(process.env.TEMP, 'keyflip-live30-'));
const page = pathToFileURL(path.resolve(process.argv[2])).href;
const proc = spawn('C:/Program Files/Google/Chrome/Application/chrome.exe', [
    '--force-renderer-accessibility', '--no-first-run', '--no-default-browser-check',
    '--disable-sync', '--disable-background-networking', '--remote-debugging-port=0',
    '--user-data-dir='+directory,'--app='+page
], {stdio:'ignore', windowsHide:true});
let socket;
async function run(){
    const portFile = path.join(directory,'DevToolsActivePort');
    for(let i=0;i<120&&!fs.existsSync(portFile);i++)await sleep(100);
    const port=fs.readFileSync(portFile,'utf8').split(/\r?\n/)[0];
    const targets=await (await fetch('http://127.0.0.1:'+port+'/json/list')).json();
    const target=targets.find(t=>t.url===page);
    if(!target)throw Error('Local test page did not open');
    socket=new WebSocket(target.webSocketDebuggerUrl);
    await new Promise((ok,no)=>{socket.onopen=ok;socket.onerror=no});
    let id=0;const pending=new Map();
    socket.onmessage=({data})=>{const msg=JSON.parse(data);if(pending.has(msg.id)){pending.get(msg.id)(msg);pending.delete(msg.id)}};
    function call(method,params={}){return new Promise(ok=>{pending.set(++id,ok);socket.send(JSON.stringify({id,method,params}))})}
    async function read(expression){const r=await call('Runtime.evaluate',{expression,returnByValue:true});if(r.result.exceptionDetails)throw Error('Test page failed');return r.result.result.value}
    await call('Page.bringToFront');
    await read("editor.focus(); window.enterCount=0; editor.addEventListener('keydown',e=>{if(e.key==='Enter')enterCount++}); score.innerText");
    console.log('READY: isolated browser PID '+proc.pid+'; '+await read('score.innerText'));
    for(let i=0;i<240;i++){
        if(await read("editor.innerText===expected.join('\\n')")){
            console.log('PASS '+await read('score.innerText')+' | Enter count: '+await read('enterCount'));
            return;
        }
        await sleep(1000);
    }
    throw Error('Timed out: '+await read('score.innerText'));
}
run().catch(e=>{console.error(e.message);process.exitCode=1}).finally(()=>{if(socket?.readyState===1){socket.send(JSON.stringify({id:9000,method:'Browser.close'}));socket.close()}else if(proc.exitCode===null)proc.kill()});
