// Simulated GNOME binding callbacks. No shell, real apps or user input.
const fs=require("node:fs");
const vm=require("node:vm");
const assert=require("node:assert/strict");
const path=require("node:path");
const source=fs.readFileSync(path.join(__dirname,"../gnome/extension.js"),"utf8")
    .replace(/^import .*$/gm,"").replace("export default class","globalThis.Ext = class");
const actions = new Map(), changed=[], notices=[];
const makeSource = id => ({id,activate(){ changed.push(id) }});
const inputs=[makeSource("us"),makeSource("ir+winkeys")];
const manager={inputSources:inputs,currentSource:inputs[0]};
const display={get_last_user_time:()=>10,focus_window:{get_pid:()=>123}};
let call,finish,lang;
const context={
    Extension:class {path='/usr/share/gnome-shell/extensions/keyflip';getSettings(){return {}}},
    Meta:{KeyBindingFlags:{IGNORE_AUTOREPEAT:1}},Shell:{ActionMode:{NORMAL:1}},
    GLib:{find_program_in_path:()=>"/opt/portable/keyflip"},global:{display,stage:{},get_pointer:()=>[0,0,0]},
    getInputSourceManager:()=>manager,
    Main:{overview:{visible:false},wm:{addKeybinding:(name,s,f,m,cb)=>actions.set(name,cb),
         removeKeybinding:name=>actions.delete(name)},sessionMode:{isLocked:false},
         notify:(name,m)=>notices.push(m)},
    Gio:{SubprocessFlags:{STDOUT_PIPE:1},Subprocess:{new(args){
        call=args
        return {communicate_utf8_async(a,b,cb){finish=()=>cb(this,{})},
           communicate_utf8_finish(){return [true,lang+"\n"]},get_successful(){return !lang.startsWith('error:')}}
    }}}
};
vm.runInNewContext(source,context);
const ext=new context.Ext();
async function run(){
    ext.enable();
    assert.equal(actions.size,2);
    assert.ok(!actions.has("keyflip-compose"));
    const schema=fs.readFileSync(path.join(__dirname,"../gnome/schemas/org.gnome.shell.extensions.keyflip.gschema.xml"),"utf8");
    assert.ok(!schema.includes("F11") && !schema.includes("keyflip-compose"));
    const flip=actions.get("keyflip-convert"),backup=actions.get("keyflip-backup");
    flip();lang="ir";await finish();assert.ok(call.includes("--winkeys"));
    assert.ok(call.includes("--target-pid") && call.includes("123") && call.includes("--shell-selection"));
    assert.equal(call[0],"/usr/bin/keyflip");
    ext.path="/home-placeholder/extensions";
    manager.currentSource=inputs[1];flip();lang="us";await finish();assert.ok(call.includes("--from-fa"));
    assert.equal(call[0],"/opt/portable/keyflip");
    backup();await finish();assert.ok(call.includes("--shell-flip"));
    const win=display.focus_window;
    flip();display.focus_window={};await finish();
    display.focus_window=win;flip();lang="";await finish();
    assert.deepEqual(changed,["ir+winkeys","us","us"]);
    assert.deepEqual(notices,[]);
    flip();lang="error:no-app";await finish();
    assert.match(notices.pop(), /AT-SPI/);
    const keys=[];
    let old="original", primary="sghl", formats=["text/plain"], owner, newer=false;
    const selection={
        get_mimetypes:()=>formats,
        connect:(event,cb)=>{owner=cb;return 5;},
        disconnect:id=>{assert.equal(id,5);owner=null;},
    };
    display.get_selection=()=>selection;
    context.global.backend={get_default_seat:()=>({create_virtual_device:()=>({
        notify_key:(_,code,state)=>keys.push([code,state]),
    })})};
    context.Meta.SelectionType={CLIPBOARD:1};
    context.GLib.timeout_add=(_,ms,fn)=>{if(ms===650){
        assert.equal(old,"سلام");
        if(newer){old="new";owner(selection,1);}
        fn();
    }};
    context.GLib.get_monotonic_time=()=>100;
    context.Clutter={ModifierType:{},InputDeviceType:{},KeyState:{PRESSED:1,RELEASED:0}};
    context.St={ClipboardType:{CLIPBOARD:1,PRIMARY:0},Clipboard:{get_default:()=>({
        get_text:(kind,cb)=>cb(null,kind?old:primary),
        set_text:(_,value)=>{old=value;owner?.(selection,1);},
    })}};
    lang='paste:'+JSON.stringify(['sghl','سلام','ir']);
    flip();await finish();
    assert.deepEqual(keys,[[29,1],[47,1],[47,0],[29,0]]);
    assert.equal(old,"original");
    assert.equal(owner,null);
    assert.deepEqual(notices,[]);
    newer=true;flip();await finish();assert.equal(old,"new");
    primary="changed";flip();await finish();assert.equal(keys.length,8);
    primary="sghl";formats=["text/html"];flip();await finish();assert.equal(keys.length,8);
    formats=[];flip();display.get_last_user_time=()=>99;await finish();assert.equal(keys.length,8);
    flip();lang="us";ext.disable();await finish();
    assert.equal(actions.size,0);
    console.log("PASS GNOME simulated actions, packaged launcher, selection guards, diagnostics and clipboard restoration");
}
run().catch(e=>{console.error(e);process.exitCode=1;});
