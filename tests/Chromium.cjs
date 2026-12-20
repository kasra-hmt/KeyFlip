// Isolated Chromium fixture. Only the newly launched profile and synthetic text are used.
const fs=require('node:fs'),path=require('node:path'),cp=require('node:child_process');
const pause=ms=>new Promise(r=>setTimeout(r,ms));
const prof=fs.mkdtempSync(path.join(process.env.TEMP,'keyflip-chromium-'));
const exe='C:/Program Files/Google/Chrome/Application/chrome.exe';
const smart=process.argv.includes('--smart'),adapter=process.argv.includes('--provider'),live=process.argv.includes('--windows')||adapter||smart,tagTitle='KeyFlipFixture-'+Date.now();
const child=cp.spawn(exe,[...(live?['--force-renderer-accessibility','--window-size=520,370']:['--headless=new']),'--disable-background-networking','--disable-sync','--disable-extensions','--no-first-run','--no-default-browser-check','--remote-debugging-port=0','--user-data-dir='+prof,'about:blank'],{stdio:'ignore',windowsHide:true});
let browser,tab;
async function connect(url){
  const ws=new WebSocket(url);await new Promise((ok,no)=>{ws.onopen=ok;ws.onerror=no;});
  let id=0; const pending=new Map(); ws.onmessage=e=>{const m=JSON.parse(e.data);if(pending.has(m.id)){const f=pending.get(m.id);pending.delete(m.id);m.error?f[1](Error(m.error.message)):f[0](m.result);}};
  return {ws,send:(method,params={})=>new Promise((yes,no)=>{const i=++id;pending.set(i,[yes,no]);ws.send(JSON.stringify({id:i,method,params}));})};
}
(async()=>{
 let active=path.join(prof,'DevToolsActivePort');for(let i=0;!fs.existsSync(active)&&i<160;i++)await pause(100);
 const [port,route]=fs.readFileSync(active,'utf8').trim().split(/\r?\n/); const host='127.0.0.1:'+port;
 browser=await connect('ws://'+host+route);
 const targets=await (await fetch('http://'+host+'/json/list')).json();tab=await connect(targets.find(x=>x.type==='page').webSocketDebuggerUrl);
 const js=async expression=>{let r=await tab.send('Runtime.evaluate',{expression,returnByValue:true});if(r.exceptionDetails)throw Error(r.exceptionDetails.exception?.description);return r.result.value;};
 const readline=require('node:readline');
 const pack=s=>s==null?'-':Buffer.from(s).toString('base64');
 const unpack=s=>s==='-'?null:Buffer.from(s,'base64').toString();
 const keymap={Home:['Home',36,0],End:['End',35,0],ShiftHome:['Home',36,8],ShiftEnd:['End',35,8],ShiftUp:['ArrowUp',38,8],ShiftDown:['ArrowDown',40,8],ShiftLeft:['ArrowLeft',37,8],ShiftRight:['ArrowRight',39,8],All:['a',65,2]};
 async function key(k){let [key,vk,mods]=keymap[k];for(const type of ['rawKeyDown','keyUp'])await tab.send('Input.dispatchKeyEvent',{type,key,code:vk===65?'KeyA':key,windowsVirtualKeyCode:vk,nativeVirtualKeyCode:vk,modifiers:mods});}
 async function selection(){return js("'value' in box?box.value.slice(box.selectionStart,box.selectionEnd):window.getSelection().toString()");}
 async function text(){return js("'value' in box?box.value:[...box.children].map(p=>p.textContent).join('\\n')");}
 if(smart){
   await tab.send('Accessibility.enable');await tab.send('Page.bringToFront');
   for(const kind of ['textarea','div'])for(const subset of [false,true]){
     let rows=Array.from({length:60},(_,i)=>['این خط درست است.','Type sghl here.','این اثممخ را نگه دار.'][i%3]);
     await js('('+function(kind,rows,title,subset){
       document.title=title;document.body.innerHTML='';const b=document.createElement(kind);b.id='box';
       b.setAttribute('role','textbox');b.setAttribute('aria-multiline','true');b.setAttribute('aria-label','KeyFlip local test input');
       if(kind==='textarea')b.value=rows.join('\n');else{b.contentEditable=true;for(const s of rows){let p=document.createElement('p');p.textContent=s;b.append(p);}}
       document.body.append(b);b.focus();window.enters=0;b.onkeydown=e=>{if(e.key==='Enter')window.enters++;};
       if(subset){
         if(kind==='textarea'){let i=rows.slice(0,4).join('\n').length+1;b.setSelectionRange(i,i+rows.slice(4,8).join('\n').length);}
         else{let r=document.createRange();r.setStart(b.children[4].firstChild,0);r.setEnd(b.children[7].firstChild,rows[7].length);getSelection().removeAllRanges();getSelection().addRange(r);}
       }
     }.toString()+')('+[kind,rows,tagTitle,subset].map(x=>JSON.stringify(x)).join(',')+')');
     await pause(400);
     const runner=cp.spawn(path.join(__dirname,'Check.exe'),['--smart-provider',String(child.pid),tagTitle],{stdio:['pipe','pipe','inherit'],windowsHide:true});
     let n=-1,puts=0,done=false;
     for await(const ln of readline.createInterface({input:runner.stdout})){
       const [op,a,b]=ln.replace(/^\uFEFF/,'').split(' ');
       if(op==='count')n=+a;
       if(op==='word'){
         let selected=await selection();if(selected!==unpack(a)){console.log('Fixture selection mismatch',puts,JSON.stringify(selected),unpack(a));runner.stdin.write('changed\n');continue;}
         await tab.send('Input.insertText',{text:unpack(b)});puts++;runner.stdin.write('ok\n');
       }
       if(op==='result'){done=ln.trim()==='result ok';if(!done)console.log(ln);}
       if(!['count','word','result'].includes(op))console.log('Fixture reader:',ln);
     }
     let total=subset?3:40,expected=rows.map((r,i)=>(!subset||i>=4&&i<8)?r.replaceAll('sghl','سلام').replaceAll('اثممخ','hello'):r);
     if(!done||n!==total||puts!==total||await text()!==expected.join('\n')||await js('window.enters')!==0)throw Error(kind+' smart draft mismatch: suggestions='+n+' writes='+puts);
     console.log(kind+' '+(subset?'selected block':'60-line draft')+': '+total+' approved substitutions, adjacent text intact, zero Enter events.');
   }
   return;
 }
 const long=Array(8).fill('sghl nkdh').join(' '),longFa=long.replaceAll('sghl nkdh','سلام دنیا');
 // before/after lines, caret offset within middle row, optional manual selection length.
 const draft='برو برام اطلاعتشو رو درار و دخفثس رو هم پیدا کن',fixed=draft.replace('دخفثس','notes');
 const cases=[
 ['Persian draft',draft,fixed,draft.length,0,'rtl'],
 ['Persian draft selection',draft,fixed,0,draft.length,'rtl'],
 ['Persian draft backup',draft,fixed,0,draft.length,'backup'],
 ['Persian draft repeated',fixed,fixed,fixed.length,0,'rtl'],
 ['Persian draft word',draft,fixed,draft.indexOf('دخفثس'),5,'rtl'],
 ['caret at end','sghl o,f isjd','سلام خوب هستی',13],['caret at start','sghl','سلام',0],['caret in middle','sghl','سلام',2],
 ['reverse Persian','اثممخ','hello',3],['blank','','',0],['spaces','  sghl  ','  سلام  ',3],
 ['wrapped English',long,longFa,32],['wrapped end',long,longFa,long.length],
 ['wrapped Persian',longFa,longFa,38],['wrapped wrong Persian',Array(8).fill('اثممخ صخقمی').join(' '),Array(8).fill('hello world').join(' '),38],
 ['explicit selection','ABC sghl DEF','ABC سلام DEF',4,4],
 ['no range provider','sghl','سلام',2,0,'unknown'],['no paragraph hint','اثممخ','hello',2,0,'visual'],
 ['single wrapped draft',long,longFa,38,0,'whole'],['emoji','🙂 sghl','🙂 سلام',5],
 ['right-to-left','اثممخ','hello',2,0,'rtl'],['reverse selection','ABC اثممخ DEF','ABC hello DEF',4,5],
 ['backup fragment','درست sghl o,f isjd درست','درست سلام خوب هستی درست',5,13,'backup'],
 ['all caps line','SGHL O,F ISJD','سلام خوب هستی',13],
 ['mixed path','/opt/demo/report.html SGHL','/opt/demo/report.html سلام',22],
 ['backup caps','keep SGHL here','keep سلام here',5,4,'backup'],
 ['backup reverse','keep اثممخ here','keep hello here',5,5,'backup'],
 ['backup empty selection','keep sghl here','keep sghl here',5,0,'backup'],
 ['backup moved','keep sghl here','keep sghl here',5,4,'backup']
 ];
 let failed=0,checked=0;
 if(adapter){
   for(const html of ['<button>Search</button>','<input readonly value="sghl">','<input type="password">']){
     await js('document.title='+JSON.stringify(tagTitle)+';document.body.innerHTML='+JSON.stringify(html)+';document.body.firstChild.setAttribute("aria-label","KeyFlip local test input");document.body.firstChild.focus()');
     await pause(120);
     const r=cp.spawnSync(path.join(__dirname,'Check.exe'),['--chat-uia',String(child.pid),tagTitle],{encoding:'utf8',windowsHide:true,timeout:14000});
     if(r.status!==1)throw Error('Non-editable control was not rejected: '+html+' '+r.stdout);
     checked++;
   }
 }
 for(const tag of ['contenteditable','textarea','search','combobox']) for(const [name,src,dst,at,manual=0,mode=''] of cases){
   const search=tag==='search'||tag==='combobox';
   if(process.env.KEYFLIP_TEST_ONLY&&!name.includes(process.env.KEYFLIP_TEST_ONLY))continue;
   if(search&&!name.startsWith('Persian draft')&&mode!=='backup'&&!['caret at end','blank','reverse Persian','explicit selection','single wrapped draft','reverse selection'].includes(name))continue;
   const rows=mode==='whole'||search?[src]:['keep this',src,'keep that'],row=rows.length===1?0:1;
   await js('('+function(tag,rows,row,at,manual,rtl){
     document.body.innerHTML='<p>Untouched heading</p><input id="neighbor" value="keep me">';
     const b=document.createElement(tag==='search'?'input':tag==='contenteditable'?'div':'textarea');b.id='box';
     Object.assign(b.style,{font:'16px monospace',width:'155px',height:'180px',whiteSpace:'pre-wrap',overflow:'auto'});
     b.dir=rtl?'rtl':'ltr';b.setAttribute('role','textbox');b.setAttribute('aria-multiline','true');b.setAttribute('aria-label','KeyFlip local test input');
     if(tag==='search'){b.type='search';b.setAttribute('role','searchbox');}
     if(tag==='combobox'){b.setAttribute('role','combobox');b.setAttribute('aria-expanded','false');}
     if(tag==='contenteditable'){b.contentEditable=true;for(const s of rows){let p=document.createElement('p');p.style.margin='0';if(s)p.textContent=s;else p.append(document.createElement('br'));b.append(p);}}
     else b.value=rows.join('\n');
     document.body.append(b);b.focus();window.enters=0;window.menus=0;
     document.oncontextmenu=()=>{window.menus++;};
     b.onkeydown=e=>{if(e.key==='Enter')window.enters++;};
     if(tag!=='contenteditable'){let i=rows.slice(0,row).reduce((a,s)=>a+s.length+1,0)+at;b.setSelectionRange(i,i+manual);}
     else{const node=b.children[row].firstChild;const r=new Range();r.setStart(node,at);r.setEnd(node,at+manual);getSelection().removeAllRanges();getSelection().addRange(r);}
   }.toString()+')('+[tag,rows,row,at,manual,mode==='rtl'].map(x=>JSON.stringify(x)).join(',')+')');
   let windowsHint;
   if(adapter){
      await js('document.title='+JSON.stringify(tagTitle));await pause(80);
      let r=cp.spawnSync(path.join(__dirname,'Check.exe'),['--chat-uia',String(child.pid),tagTitle],{encoding:'utf8',windowsHide:true,timeout:14000});
      if(r.status!==0)throw Error('Editor not reported as editable: '+r.stdout);
      const rec=r.stdout.split(/\r?\n/).find(x=>x.startsWith('HINT|'));windowsHint=rec.split('|').slice(1).map(unpack);
      if(process.env.KEYFLIP_TEST_TRACE)console.log(tag,name,r.stdout.trim().slice(0,200));
   }else if(live){
      if((!search&&tag!=='contenteditable')||!['caret at end','reverse Persian','explicit selection','reverse selection'].includes(name))continue;
      await js('document.title='+JSON.stringify(tagTitle));await tab.send('Page.bringToFront');await pause(450);
      for(const mode of ['--chat-uia','--chat-win']){
        await tab.send('Page.bringToFront');await pause(150);
        if(await text()!==rows.join('\n')||!await js('document.hasFocus()&&document.activeElement===box'))throw Error('Fixture focus or text changed, stopping');
        const r=cp.spawnSync(path.join(__dirname,'Check.exe'),[mode,String(child.pid),tagTitle],{encoding:'utf8',windowsHide:true,timeout:14000});
        console.log(tag,name,mode,r.status);if(r.status!==0)throw Error('Windows fixture did not pass ('+mode+')');
        if(mode==='--chat-win'&&!r.stdout.includes(name.startsWith('reverse')?'typing-other':'typing-fa'))throw Error('Unexpected keyboard after '+name);
      }
      const expected=[...rows];expected[row]=dst;if(await text()!==expected.join('\n')||await js('window.enters')!==0)throw Error('Unexpected real input result');checked++;continue;
   }
   checked++;const runner=cp.spawn(path.join(__dirname,'Check.exe'),['--chat-bridge'],{stdio:['pipe','pipe','inherit'],windowsHide:true});
   const write=s=>runner.stdin.write(s+'\n');
   const hint=windowsHint||((!manual&&!['unknown','visual','whole'].includes(mode))?[src.slice(0,at),src.slice(at),null]:[null,null,mode==='whole'?src:null]);
   for(const s of hint)write(pack(s));write(mode==='backup'?'2':adapter||manual||mode==='unknown'?'1':'0');
   let status='no reply',reads=0;
   for await(const line0 of readline.createInterface({input:runner.stdout})){
      const line=line0.replace(/^\uFEFF/,''); const [op,a,b]=line.split(' ');
      if(mode==='backup'&&['key','move','precise'].includes(op)){runner.kill();throw Error('Backup tried to navigate in '+name);}
      if(op==='read'&&name==='backup moved'&&++reads===2)await js("if ('value' in box) box.setSelectionRange(0,4); else getSelection().collapseToStart()");
      if((op==='key'&&a==='All')||(src===''&&['key','move','precise','put'].includes(op))){runner.kill();throw Error('Unsafe action in '+tag+' '+name);}
      if(op==='precise'){
         if(await text()!==unpack(a)){write('unsupported');continue;}
         await js("if ('value' in box) box.setSelectionRange(0,box.value.length); else getSelection().selectAllChildren(box)");
         write(await selection()===unpack(a)?'ok':'unsupported');continue;
      }
      if(op==='key'){await key(a);if(process.env.KEYFLIP_TEST_TRACE&&tag==='contenteditable'&&['wrapped end','wrapped Persian'].includes(name))console.log(name,a,JSON.stringify(await selection()),await js("getSelection().anchorOffset+'->'+getSelection().focusOffset"));write('ok');}
      else if(op==='move'){const right=+a===1,shift=+b===1,n=+line.split(' ')[3];for(let j=0;j<n;j++){for(const type of ['rawKeyDown','keyUp'])await tab.send('Input.dispatchKeyEvent',{type,key:right?'ArrowRight':'ArrowLeft',code:right?'ArrowRight':'ArrowLeft',windowsVirtualKeyCode:right?39:37,modifiers:shift?8:0});}write('ok');}
      else if(op==='read'){let selected=await selection();if(process.env.KEYFLIP_TEST_TRACE&&tag==='contenteditable'&&['reverse Persian','wrapped Persian'].includes(name))console.log(name,JSON.stringify(selected),await js("[getSelection().anchorOffset,getSelection().focusOffset]"));write(pack(selected));}
      else if(op==='put'){if((await selection())!==unpack(a))write('changed');else{await tab.send('Input.insertText',{text:unpack(b)});write('ok');}}
      else if(op==='done'){status=unpack(a);break;}else throw Error('unexpected '+line);
   }
   runner.stdin.end();let expected=[...rows];expected[row]=dst;
   const refused=name==='backup moved'||name==='backup empty selection';
   const actual=await text(),ok=(refused?status!=null&&status!=='no reply':status===null)&&actual===expected.join('\n')&&await js("window.enters===0&&document.activeElement===box&&neighbor.value==='keep me'&&neighbor.selectionStart===neighbor.selectionEnd");
   if(!ok||await js('window.menus!==0')){failed++;console.log('FAIL',tag,name,JSON.stringify({status,actual}));}
 }
 console.log(checked+' Chromium composer cases, '+failed+' failures.');if(failed)process.exitCode=1;
})().catch(e=>{console.error(e.message);process.exitCode=1;}).finally(async()=>{if(tab)tab.ws.close();if(browser){await browser.send('Browser.close').catch(()=>{});browser.ws.close();}else if(child.exitCode==null)child.kill();});
