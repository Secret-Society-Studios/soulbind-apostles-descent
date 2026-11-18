import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';

const root = process.cwd();
const full = p => {
  const result = path.resolve(root,p);
  if (!result.startsWith(path.join(root,'Assets') + path.sep)) throw new Error(`Outside Assets: ${p}`);
  return result;
};
function walk(dir) {
  return fs.readdirSync(dir,{withFileTypes:true}).flatMap(e=>e.isDirectory()?walk(path.join(dir,e.name)):[path.join(dir,e.name)]);
}
const relative = p => path.relative(root,p).replaceAll('\\','/');
const inventory = fs.readFileSync('Docs/AssetInventory.txt','utf8');
const other = inventory.split('OTHER FILES — NOT IN THE SCANNED RUNTIME GRAPH')[1].split('\nRENAMES')[0].trim().split('\n');
let candidates = new Set(other.filter(p =>
  ((p.startsWith('Assets/Art/') || p.startsWith('Assets/Audio/')) && !p.includes('/Edgeborder/') && !p.includes('/Models/') && !/(_README\.txt|\.gitkeep)$/.test(p)) ||
  p.startsWith('Assets/_Recovery/') ||
  ['Assets/Prefabs/UI/HealthBar.prefab','Assets/Prefabs/UI/CorruptionMeter.prefab'].includes(p)
));
const files = walk('Assets').map(relative);
const textExtensions = new Set(['.asset','.prefab','.unity','.mat','.controller','.anim','.shader','.hlsl','.cginc','.shadergraph','.scenetemplate','.inputactions','.cs','.asmdef']);
const guids = new Map();
for (const p of candidates) {
  if (!fs.existsSync(full(p))) throw new Error(`Stale inventory: ${p}`);
  if (fs.existsSync(full(p+'.meta'))) {
    const guid = /^guid: (\w+)/m.exec(fs.readFileSync(full(p+'.meta'),'utf8'))?.[1];
    if (guid) guids.set(guid,p);
  }
}
const texts = files.filter(p=>p.endsWith('.meta') || textExtensions.has(path.extname(p))).map(p=>[p,fs.readFileSync(full(p),'utf8')]);
// A file referenced by any retained asset, importer or source code is not eligible.
// Repeat because retaining one candidate can retain its dependencies too.
const retained = new Map();
let changed;
do {
  changed = false;
  for (const [p,content] of texts) {
    const owner = p.endsWith('.meta')?p.slice(0,-5):p;
    if (candidates.has(owner)) continue;
    for (const match of content.matchAll(/guid:\s*([a-f0-9]{32})/g)) {
      const target = guids.get(match[1]);
      if (candidates.delete(target)) { retained.set(target,`Referenced by ${p}`); changed=true; }
    }
    if (p.endsWith('.cs')) for (const target of candidates) {
      if (content.includes(target) || content.includes(path.posix.basename(target))) {
        candidates.delete(target); retained.set(target,`Named in ${p}`); changed=true;
      }
    }
  }
} while (changed);
const entries = [];
for (const p of [...candidates].sort()) {
  for (const item of [p,p+'.meta']) if (fs.existsSync(full(item))) {
    entries.push({path:item,bytes:fs.statSync(full(item)).size,sha256:crypto.createHash('sha256').update(fs.readFileSync(full(item))).digest('hex')});
  }
}
const plan={assets:candidates.size,bytes:entries.reduce((n,e)=>n+e.bytes,0),entries,retained:[...retained].map(([path,reason])=>({path,reason}))};
fs.writeFileSync('Docs/RemovedAssets.json',JSON.stringify(plan,null,2)+'\n');
console.log(JSON.stringify({assets:plan.assets,megabytes:Math.round(plan.bytes/1024/1024*10)/10,retained:plan.retained},null,2));
