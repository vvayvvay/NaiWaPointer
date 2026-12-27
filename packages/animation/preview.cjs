// Export the boxing loop from the exact PNGs used by both desktop clients.
const fs = require('node:fs');
const {spawnSync} = require('node:child_process');
const {actions, atlasPath, readAtlas} = require('./atlas.cjs');

process.chdir(__dirname);
const {clips} = readAtlas(fs.readFileSync(atlasPath));
const boxing = clips[actions.findIndex(a => a.name === 'Boxing')];
if (!boxing) throw Error('Rebuild the atlas to include Boxing');
fs.mkdirSync('build', {recursive: true});
const result = spawnSync(process.env.FFMPEG || 'ffmpeg', [
  '-hide_banner', '-loglevel', 'error', '-f', 'image2pipe', '-framerate', String(boxing.frames / 6),
  '-vcodec', 'png', '-i', 'pipe:0', '-c:v', 'libwebp_anim', '-quality', '93',
  '-loop', '0', '-y', 'build/组合拳.webp'
], {input: Buffer.concat(boxing.images), stdio: ['pipe', 'inherit', 'inherit'], windowsHide: true});
if (result.error) throw result.error;
if (result.status !== 0) throw Error('Failed to encode the preview');
