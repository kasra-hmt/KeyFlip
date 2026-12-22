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
const display={focus_window:{get_pid:()=>123}};
let call,finish,lang;
const context={
    Extension:class {getSettings(){return {}}},
    Meta:{KeyBindingFlags:{IGNORE_AUTOREPEAT:1}},Shell:{ActionMode:{NORMAL:1}},
    GLib:{find_program_in_path:()=>"/usr/bin/keyflip"},global:{display},
    getInputSourceManager:()=>manager,
    Main:{wm:{addKeybinding:(name,s,f,m,cb)=>actions.set(name,cb),
         removeKeybinding:name=>actions.delete(name)},sessionMode:{isLocked:false},
         notify:(name,m)=>notices.push(m)},
    Gio:{SubprocessFlags:{STDOUT_PIPE:1},Subprocess:{new(args){
        call=args
        return {communicate_utf8_async(a,b,cb){finish=()=>cb(this,{})},
           communicate_utf8_finish(){return [true,lang+"\n"]},get_successful(){return true}}
    }}}
};
vm.runInNewContext(source,context);
const ext=new context.Ext();
ext.enable();
assert.equal(actions.size,3);
actions.get("keyflip-compose")();lang="ir";finish();
assert.ok(call.includes("--compose") && call.includes("--target-pid") && call.includes("123"));
assert.deepEqual(changed,[]);
const flip=actions.get("keyflip-convert"),backup=actions.get("keyflip-backup");
flip();lang="ir";finish();assert.ok(call.includes("--winkeys"));
assert.ok(call.includes("--target-pid") && call.includes("123"));
manager.currentSource=inputs[1];flip();lang="us";finish();assert.ok(call.includes("--from-fa"));
backup();finish();assert.ok(call.includes("--shell-flip"));
flip();display.focus_window={};finish();
flip();lang="";finish();
flip();lang="us";ext.disable();finish();
assert.deepEqual(changed,["ir+winkeys","us","us"]);
assert.equal(actions.size,0);
assert.deepEqual(notices,[]);
console.log("PASS GNOME mock actions, both destinations, backup, changed focus, empty response and disable");
