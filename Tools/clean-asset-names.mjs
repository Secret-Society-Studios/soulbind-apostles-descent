import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';

const root = process.cwd();
const full = p => {
  const result = path.resolve(root, p);
  if (!result.startsWith(root + path.sep)) throw new Error(`Outside project: ${p}`);
  return result;
};
function walk(dir) {
  return fs.readdirSync(full(dir), {withFileTypes:true}).flatMap(e => {
    const p = `${dir}/${e.name}`;
    return e.isDirectory() ? walk(p) : [p];
  });
}
const hash = p => crypto.createHash('sha256').update(fs.readFileSync(full(p))).digest('hex');
const textTypes = new Set(['.asset','.prefab','.unity','.mat','.controller','.overridecontroller','.anim','.shader','.shadergraph','.inputactions','.rendertexture','.fontsettings']);
function index() {
  const files = walk('Assets').filter(p => !p.endsWith('.meta'));
  const byGuid = new Map();
  for (const p of files) {
    if (!fs.existsSync(full(p+'.meta'))) continue;
    const guid = /^guid: ([a-f0-9]{32})/m.exec(fs.readFileSync(full(p+'.meta'),'utf8'))?.[1];
    if (guid) {
      if (byGuid.has(guid)) throw new Error(`Duplicate GUID: ${p}`);
      byGuid.set(guid,p);
    }
  }
  return {files,byGuid};
}
const before = index();
const previousRenames = fs.existsSync(full('Docs/AssetRenames.json'))
  ? JSON.parse(fs.readFileSync(full('Docs/AssetRenames.json'),'utf8')) : [];
const explicit = new Map(Object.entries({
  'Assets/Art/UI/HUD/pixil-layer-0.png':'apostle_hud_frame.png',
  'Assets/Art/UI/HUD/pixil-layer-1.png':'apostle_souls_bar.png',
  'Assets/Art/UI/HUD/pixil-layer-2.png':'apostle_corruption_bar.png',
  'Assets/Art/UI/HUD/Vessel.png':'vessel_heart_icon.png',
  'Assets/Art/UI/HUD/Soul Draft.png':'souls_icon.png',
  'Assets/Art/UI/HUD/Corruption.png':'corruption_icon.png',
  'Assets/Art/UI/HUD/Defense.png':'defense_icon.png',
  'Assets/Art/Map/MapBoard.png':'island_board.png',
  'Assets/Art/Map/Map.png':'island_background.png',
  'Assets/Art/Icon/SQUARE TRANSPARENT DAFOOL.png':'fool_square_transparent.png',
  'Assets/Art/Icon/SQUARE MUSTARD.png':'mustard_square.png',
  'Assets/Audio/Music/soulbind-battlemusic.wav':'match_battle.wav',
}));
const snake = value => value.replace(/([a-z])([A-Z])/g,'$1_$2').replace(/[^a-zA-Z0-9]+/g,'_').replace(/^_|_$/g,'').toLowerCase();
const renames = [];
for (const p of before.files) {
  if (!p.startsWith('Assets/Art/') && !p.startsWith('Assets/Audio/')) continue;
  // Keep vendor model bundles and established names; clean ambiguous exports and source names.
  if (p.includes('/Edgeborder/') || p.includes('/Models/') || p.endsWith('_README.txt')) continue;
  const ext = path.posix.extname(p);
  const base = path.posix.basename(p, ext);
  let name = explicit.get(p);
  if (!name && /^pixil-frame-\d+$/.test(base)) {
    const context = p.includes('/SevereCorrupted/')
      ? 'severe_corrupted_' + snake(path.posix.basename(path.posix.dirname(p)).replace(/^10\+corr_/,''))
      : snake(path.posix.basename(path.posix.dirname(p)));
    name = `${context}_${base.match(/\d+$/)[0].padStart(2,'0')}${ext}`;
  }
  if (!name && /^pixilart-animation\d+$/.test(base)) {
    const parts = p.split('/');
    const context = parts[4];
    name = `${snake(context)}_preview${ext}`;
  }
  if (!name && p.includes('/Sprites/Cards/Fronts/')) name = snake(base.replace(/-1$/,'')) + ext;
  if (!name && (/\s|\(|\)/.test(base) || /-\d{8}-\d{6}$/.test(base)))
    name = snake(base.replace(/-\d{8}-\d{6}$/,'_source').replace(/\((\d+)\)/g,'variant_$1')) + ext;
  if (name && name !== path.posix.basename(p)) {
    const target = path.posix.join(path.posix.dirname(p),name);
    renames.push({from:p,to:target,guid:/^guid: (\w+)/m.exec(fs.readFileSync(full(p+'.meta'),'utf8'))[1],assetHash:hash(p),metaHash:hash(p+'.meta')});
  }
}
// Validate the entire plan before moving anything, including case-insensitive Windows collisions.
const destinations = new Set();
for (const r of renames) {
  const key = r.to.toLowerCase();
  if (destinations.has(key) || fs.existsSync(full(r.to)) || fs.existsSync(full(r.to+'.meta'))) throw new Error(`Rename collision: ${r.to}`);
  destinations.add(key);
}
fs.mkdirSync(full('Docs'),{recursive:true});
const history = [...previousRenames,...renames];
fs.writeFileSync(full('Docs/AssetRenames.json'),JSON.stringify(history,null,2)+'\n');
for (const r of renames) {
  fs.renameSync(full(r.from),full(r.to));
  fs.renameSync(full(r.from+'.meta'),full(r.to+'.meta'));
}
// Update project-owned literal paths and documentation. Serialized GUID references need no edits.
for (const p of [...walk('Assets/Scripts'),...walk('Docs'),...walk('ProjectSettings')]) {
  if (!/\.(cs|md|txt|asset)$/.test(p)) continue;
  let content = fs.readFileSync(full(p),'utf8');
  const previous = content;
  for (const r of renames) {
    content = content.split(r.from).join(r.to);
    const oldName = path.posix.basename(r.from);
    if (before.files.filter(f => path.posix.basename(f) === oldName).length === 1)
      content = content.split(oldName).join(path.posix.basename(r.to));
  }
  content = content.replace('Red sampled from pixil-layer-0.','Red sampled from apostle_hud_frame.png.');
  if (content !== previous) fs.writeFileSync(full(p),content);
}
const after = index();
if (before.byGuid.size !== after.byGuid.size || [...before.byGuid.keys()].some(g => !after.byGuid.has(g))) throw new Error('GUID set changed');
for (const r of renames) {
  if (hash(r.to) !== r.assetHash || hash(r.to+'.meta') !== r.metaHash) throw new Error(`Asset/import settings changed: ${r.to}`);
}
const refs = content => [...content.matchAll(/guid:\s*([a-f0-9]{32})/g)].map(m=>m[1]).filter(g=>!/^0+$/.test(g));
const dependencies = new Map();
const referencedBy = new Map();
for (const p of after.files) {
  let content = fs.existsSync(full(p+'.meta')) ? fs.readFileSync(full(p+'.meta'),'utf8') : '';
  if (textTypes.has(path.posix.extname(p))) content += fs.readFileSync(full(p),'utf8');
  const deps = [...new Set(refs(content).map(g=>after.byGuid.get(g)).filter(q=>q && q!==p))];
  dependencies.set(p,deps);
  for (const q of deps) {
    if (!referencedBy.has(q)) referencedBy.set(q,new Set());
    referencedBy.get(q).add(p);
  }
}
const roots = new Set(after.files.filter(p=>p.includes('/Resources/')));
const build = fs.readFileSync(full('ProjectSettings/EditorBuildSettings.asset'),'utf8');
for (const match of build.matchAll(/enabled: 1\s+path: (.+)/g)) roots.add(match[1].trim());
for (const p of walk('ProjectSettings')) {
  for (const guid of refs(fs.readFileSync(full(p),'utf8'))) if (after.byGuid.has(guid)) roots.add(after.byGuid.get(guid));
}
const used = new Set();
function visit(p) { if (used.has(p)) return; used.add(p); for (const q of dependencies.get(p)??[]) visit(q); }
for (const p of roots) visit(p);
const reportFiles = after.files.filter(p=>!p.endsWith('.cs') && !p.endsWith('.asmdef') && !p.endsWith('.asmref'));
const usedFiles = reportFiles.filter(p=>used.has(p)).sort();
const lines = [
  'SOULBIND — PROJECT ASSET INVENTORY',
  '',
  `Renamed files: ${history.length}. Asset bytes, .meta bytes, and GUIDs were verified unchanged during each rename.`,
  `Referenced/bundled assets: ${usedFiles.length} (scripts and assembly definitions excluded).`,
  '',
  'Scope: enabled build scenes, every Assets/**/Resources file, ProjectSettings GUID references,',
  'and their transitive project-owned serialized GUID dependencies. Resources files are bundled,',
  'but their presence does not prove they are displayed/played during every match.',
  'Imported binary model internals, package assets and engine-generated assets are not enumerated.',
  'Files outside this graph are NOT proven unused; editor tools, source art and dynamic loaders may use them.',
  '', 'REFERENCED / BUNDLED ASSETS', ''
];
let group='';
for (const p of usedFiles) {
  const next = path.posix.dirname(p);
  if (next!==group) { group=next; lines.push('',`[${group}]`); }
  lines.push(`  ${path.posix.basename(p)}`);
  const users = [...(referencedBy.get(p)??[])].filter(q=>used.has(q));
  lines.push(`    Via: ${roots.has(p)?'build/project settings or Resources root':users.join('; ')}`);
}
lines.push('', 'OTHER FILES — NOT IN THE SCANNED RUNTIME GRAPH', '');
for (const p of reportFiles.filter(p=>!used.has(p)).sort()) lines.push(p);
lines.push('', 'RENAMES', '');
for (const r of history) lines.push(`${r.from}\n  -> ${r.to}`);
fs.writeFileSync(full('Docs/AssetInventory.txt'),lines.join('\n')+'\n');
console.log(JSON.stringify({renamed:renames.length,used:usedFiles.length,other:reportFiles.length-usedFiles.length,preservedGuids:after.byGuid.size},null,2));
