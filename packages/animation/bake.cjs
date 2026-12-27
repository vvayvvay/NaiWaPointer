const fs = require('node:fs');
const {chromium} = require('playwright-core');
const {actions, atlasPath, readAtlas, encodeAtlas} = require('./atlas.cjs');

process.chdir(__dirname);
const args = process.argv.slice(2);
const sample = args[0] === '--sample';
if (sample) args.shift();
const selected = actions.findIndex(a => a.name === args[0]);
if (args.length > 1 || (args.length && selected < 0)) {
  throw Error('Choose one action: ' + actions.map(a => a.name).join(', '));
}
const png = url => Buffer.from(url.split(',')[1], 'base64');

async function loadModel(browser) {
  const page = await browser.newPage({viewport: {width: 540, height: 540}});
  page.on('pageerror', error => console.error(error.message));
  const modules = new Map([
    ['/model.mjs', 'model.mjs'],
    ['/three.module.js', 'node_modules/three/build/three.module.js'],
    ['/three.core.js', 'node_modules/three/build/three.core.js'],
  ]);
  await page.route('**/*', route => {
    const {pathname} = new URL(route.request().url());
    if (pathname === '/') {
      return route.fulfill({contentType: 'text/html', body: '<script type="module" src="/model.mjs"></script>'});
    }
    if (!modules.has(pathname)) return route.abort();
    return route.fulfill({contentType: 'text/javascript', path: modules.get(pathname)});
  });
  await page.goto('http://animation.test/');
  await page.waitForFunction(() => typeof window.renderNaiwa === 'function', null, {timeout: 18000});
  return page;
}

async function bakeClip(page, id, atlas) {
  const {name, views, frames, includeEnd} = actions[id];
  const images = [];
  for (let view = 0; view < views; view++) {
    const angle = views === 1 ? 0 : name === 'Run' ? -Math.PI * 2 * view / views : -Math.PI * view / (views - 1);
    const result = await page.evaluate(({id, angle, frames, includeEnd}) => {
      const pictures = [], tips = [];
      for (let i = 0; i < frames; i++) {
        pictures.push(window.renderNaiwa(id, i / (includeEnd ? frames - 1 : frames), angle));
        if (id === 1) tips.push(...window.finger);
      }
      return {pictures, tips};
    }, {id, angle, frames, includeEnd});
    for (const url of result.pictures) images.push(png(url));
    if (id === 1) {
      atlas.tips = Buffer.alloc(result.tips.length * 4);
      result.tips.forEach((n, i) => atlas.tips.writeFloatLE(n, 4 * i));
    }
  }
  atlas.clips[id] = {views, frames, images};
  console.log('Baked', name, images.length, 'frames');
}

async function run() {
  const browser = await chromium.launch({
    channel: 'chrome', headless: true,
    args: ['--enable-unsafe-swiftshader', '--disable-background-timer-throttling', '--use-angle=swiftshader'],
  });
  try {
    const page = await loadModel(browser);
    if (sample) {
      fs.mkdirSync('build', {recursive: true});
      const order = selected < 0 ? [2,1,4,6,5,3,0,7, ...actions.slice(8).map((_, i) => i + 8)] : [selected];
      const file = selected < 0 ? '动作分解' : actions[selected].name;
      if (selected < 0) fs.writeFileSync('build/模型三视图.png', png(await page.evaluate(() => window.turnaround())));
      fs.writeFileSync('build/' + file + '.png', png(await page.evaluate(ids => window.study(ids), order)));
      console.log('Rendered build/' + file + '.png');
      return;
    }
    const atlas = selected < 0 ? {clips: []} : readAtlas(fs.readFileSync(atlasPath));
    for (const id of actions.keys()) {
      if (selected < 0 || selected === id) await bakeClip(page, id, atlas);
    }
    const output = encodeAtlas(atlas);
    readAtlas(output);
    const stage = atlasPath + '.' + process.pid + '.tmp';
    try {
      fs.writeFileSync(stage, output, {flag: 'wx'});
      fs.renameSync(stage, atlasPath);
    } finally {
      fs.rmSync(stage, {force: true});
    }
  } finally {
    await browser.close();
  }
}

run().catch(error => { console.error(error); process.exitCode = 1; });
