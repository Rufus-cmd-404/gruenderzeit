// Importiert heruntergeladene Asset-Store-Pakete gezielt nach Assets/ThirdParty/<Name>/ (GUIDs bleiben erhalten).
// Aufruf im Projektordner: node Tools/import_packages.js [--list Ordner] [Name ...]
// Nicht übernommen werden Skripte, Demoszenen und Varianten für andere Render-Pipelines.
const fs = require('fs'), path = require('path'), zlib = require('zlib');
const { Readable } = require('stream');

const BASE = path.join(process.env.APPDATA, 'Unity', 'Asset Store-5.x'), TARGET = 'Assets/ThirdParty';
const SRP = /\/(HDRP|Standard|Legacy|Built-?in)\//i;
// Name im Projekt: Dateiname beginnt mit, ursprünglicher Ordner, ausschließen, nur diese (beides optional)
const PACKAGES = {
  CardboardBoxes: { keepSize: true, file: 'Cardboard Boxes with Tape', root: 'Assets/GVOZDY/Cardboard Boxes with Tape/' },
  TransportSounds: { keepSize: true, file: 'Car and transportation sounds', root: 'Assets/Car and transportation sounds collection/' },
  BuildingKit: { keepSize: true, file: 'Versatile Building Kit', root: 'Assets/Mellow Fox studios/Versatile Building Kit - 15 Medium Poly Models for Game Development/' },
  Trees: { keepSize: true, file: 'European Forests', root: 'Assets/Realistic Tree/', exclude: SRP },
  StreetLights: { keepSize: true, file: 'Street Lights Pack 01', root: 'Assets/Sat Productions/G-01/Street Lights Pack 01/', exclude: /\/Scenes\// },
  IndustrialZone: { keepSize: true, file: 'Industrial Zone Modular Pack', root: 'Assets/Industrial_Zone_Modular_Pack/' },
  // Settings trägt dieselben GUIDs wie Assets/Settings und würde die URP-Einstellungen des Projekts stören
  CarGarage: { file: 'Car garage shop', root: 'Assets/MarioParadiso/', nestedOnly: true, exclude: /\/(Demo|Settings|TutorialInfo)\/|\/Readme\.asset$/ },
  Barn: { file: 'The Barn', root: 'Assets/the_barn/', exclude: /TERRAIN|\/scenes\/|\.exr$|\.asset$/i },
  Diner: { file: 'Dine Dash', root: 'Assets/RetroStyleGames/', exclude: /\/(BRP|HDRP|Scenes)\/|_(BRP|HDRP)\./ },
  // RSG_Lit liegt mit derselben GUID schon in Diner
  GasDash: { file: 'Gas Dash', root: 'Assets/RetroStyleGames/', exclude: /\/Scenes\/|\/RSG_Lit\.shadergraph$|\.(hdr|exr)$/i },
  TownHouses: { file: 'Town Houses Pack', root: 'Assets/Houses_Pack/' },
  CornerStore: { file: 'Free House 01', root: 'Assets/Free_Building_01/' },
  VillageBuildings: { file: 'Village Buildings', root: 'Assets/Village Buildings/' },
  Cabin: { file: 'Furnished Cabin', root: 'Assets/FurnishedCabin/', exclude: /\/Scenes\/|PlayerFPS|\.(exr|asset)$/i },
  GasStation: { file: 'Countryside gas station', root: 'Assets/VGtiXN/Countryside gas station/', exclude: /\/DemoScenes\/|Terrain|\.asset$/i },
  Bushes: { file: 'Yughues Free Bushes', root: 'Assets/YughuesFreeBushes2018/' },
  Kiosk: { file: 'Kiosk', root: 'Assets/Kiosk/', exclude: /example_scene|\.(exr|hdr|asset)$/i },
};
const ALLOWED = new Set(['.fbx', '.obj', '.mat', '.prefab', '.png', '.tga', '.jpg', '.jpeg', '.tif', '.tiff', '.psd', '.bmp', '.exr', '.wav', '.mp3', '.ogg',
  '.shadergraph', '.shadersubgraph', '.shader', '.hlsl', '.cginc', '.terrainlayer', '.txt', '.md', '.pdf', '.asset']);

/** Liest ein .unitypackage als Strom. want(guid, teil, größe) liefert eine Senke (write, end) oder null. */
async function walk(stream, want) {
  let buf = Buffer.alloc(0), left = 0, pad = 0, sink = null, longName = null, collect = null;
  for await (const chunk of stream.pipe(zlib.createGunzip())) {
    buf = buf.length ? Buffer.concat([buf, chunk]) : chunk;
    while (true) {
      if (left > 0) {
        const n = Math.min(left, buf.length);
        if (!n) break;
        const part = buf.subarray(0, n);
        if (collect) collect.push(Buffer.from(part)); else if (sink) sink.write(part);
        buf = buf.subarray(n); left -= n;
        if (left) break;
        if (collect) { longName = Buffer.concat(collect).toString('utf8').replace(/\0.*$/s, ''); collect = null; }
        if (sink) { sink.end(); sink = null; }
      }
      if (pad > 0) { const n = Math.min(pad, buf.length); buf = buf.subarray(n); pad -= n; if (pad) break; }
      if (buf.length < 512) break;
      const h = buf.subarray(0, 512); buf = buf.subarray(512);
      if (h[0] === 0) continue;
      const text = (a, b) => h.toString('utf8', a, b).replace(/\0.*$/s, '');
      const size = parseInt(text(124, 136).trim() || '0', 8), type = String.fromCharCode(h[156]);
      const prefix = text(345, 500), name = longName || (prefix && text(257, 262) === 'ustar' ? prefix + '/' : '') + text(0, 100);
      longName = null; left = size; pad = (512 - size % 512) % 512;
      if (type === 'L') { collect = []; continue; }
      if (type !== '0' && type !== '\0') continue;
      const parts = name.replace(/^\.\//, '').split('/');
      sink = parts.length === 2 ? want(parts[0], parts[1], size) : null;
      if (sink && !size) { sink.end(); sink = null; }
    }
  }
}

const memory = done => { const b = []; return { write: d => b.push(Buffer.from(d)), end: () => done(Buffer.concat(b)) }; };
// Texturen auf 1K begrenzen: 4K-Originale kosten nur Speicher
const meta = file => memory(b => { fs.mkdirSync(path.dirname(file), { recursive: true }); fs.writeFileSync(file, b.toString('utf8').replace(/maxTextureSize: (2048|4096|8192|16384)/g, 'maxTextureSize: 1024')); });
const disk = file => { fs.mkdirSync(path.dirname(file), { recursive: true }); const fd = fs.openSync(file, 'w'); return { write: d => fs.writeSync(fd, d), end: () => fs.closeSync(fd) }; };
const safe = rel => rel && !path.isAbsolute(rel) && !rel.includes(':') && !rel.split(/[\\/]/).includes('..');

async function importPackage(name, open, p, listFile, depth = 0) {
  const names = {}, sizes = {};
  await walk(open(), (guid, part, size) => {
    if (part === 'asset') sizes[guid] = size;
    return part === 'pathname' ? memory(b => { names[guid] = b.toString('utf8').split('\n')[0]; }) : null;
  });
  if (listFile) fs.appendFileSync(listFile, Object.entries(names).filter(([g]) => g in sizes).map(([g, n]) => `${(sizes[g] / 1e6).toFixed(2)}\t${n}`).sort((a, b) => a.split('\t')[1] < b.split('\t')[1] ? -1 : 1).join('\n') + '\n');
  const targets = {}, nested = {};
  let skipped = 0;
  for (const [guid, full] of Object.entries(names)) {
    if (!(guid in sizes)) continue;
    if (p.nestedOnly && depth === 0 && !full.endsWith('.unitypackage')) { skipped++; continue; }
    const ext = path.extname(full).toLowerCase(), rel = full.startsWith(p.root) ? full.slice(p.root.length) : full.replace(/^Assets\//, '');
    if (ext === '.unitypackage') { if (/urp|universal/i.test(path.basename(full))) nested[guid] = full; continue; }
    if (!ALLOWED.has(ext) || (p.exclude && p.exclude.test('/' + full)) || (p.only && !p.only.test(full)) || !safe(rel)) { skipped++; continue; }
    targets[guid] = `${TARGET}/${name}/${rel}`;
  }
  const inner = [], withMeta = new Set();
  await walk(open(), (guid, part) => {
    if (nested[guid] && part === 'asset') return memory(b => inner.push([nested[guid], b]));
    if (listFile || !targets[guid]) return null;
    if (part === 'asset.meta') withMeta.add(guid);
    return part === 'asset' ? disk(targets[guid]) : part === 'asset.meta' ? (p.keepSize ? disk : meta)(targets[guid] + '.meta') : null;
  });
  // Sehr alte Pakete haben keine .meta: GUID aus dem Ordnernamen übernehmen, sonst reißen die Verweise ab
  if (!listFile) for (const [guid, file] of Object.entries(targets)) if (!withMeta.has(guid)) fs.writeFileSync(file + '.meta', `fileFormatVersion: 2\nguid: ${guid}\n`);
  console.log('  '.repeat(depth) + `${name}: ${Object.keys(targets).length} Dateien, ${skipped} ausgelassen`);
  // Unterpakete zuletzt: sie ersetzen Built-in-Materialien durch die URP-Fassung
  for (const [file, data] of inner) {
    console.log('  '.repeat(depth + 1) + 'Unterpaket ' + path.basename(file));
    if (listFile) fs.appendFileSync(listFile, '--- ' + file + '\n');
    await importPackage(name, () => Readable.from([data]), p, listFile, depth + 1);
  }
}

(async () => {
  const args = process.argv.slice(2), at = args.indexOf('--list'), listDir = at >= 0 ? args.splice(at, 2)[1] : null;
  const files = fs.readdirSync(BASE, { recursive: true }).filter(f => f.endsWith('.unitypackage')).map(f => path.join(BASE, f));
  for (const [name, p] of Object.entries(PACKAGES)) {
    if (args.length && !args.includes(name)) continue;
    const file = files.find(f => path.basename(f).startsWith(p.file));
    if (!file) { console.log(name, 'FEHLT: im Package Manager herunterladen'); continue; }
    const listFile = listDir ? path.join(listDir, name + '.txt') : null;
    if (listFile) fs.writeFileSync(listFile, '');
    await importPackage(name, () => fs.createReadStream(file, { highWaterMark: 1 << 20 }), p, listFile);
  }
})();
