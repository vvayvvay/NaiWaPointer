const assert = require('node:assert/strict');
const path = require('node:path');

// Array index is the NAI2 action ID. Append new clips to preserve existing IDs.
const actions = [
  {name: 'Idle',      views: 5,  frames: 36},
  {name: 'Kungfu',    views: 1,  frames: 27},
  {name: 'Run',       views: 64, frames: 24},
  {name: 'LaughDown', views: 1,  frames: 120, includeEnd: true},
  {name: 'Love',      views: 1,  frames: 54},
  {name: 'Laugh',     views: 1,  frames: 120, includeEnd: true},
  {name: 'Phone',     views: 1,  frames: 46},
  {name: 'Boxing',    views: 1,  frames: 180, includeEnd: true},
];
const atlasPath = path.resolve(__dirname, '../../shared/poses.bin');

function integer(value) {
  const data = Buffer.alloc(4);
  data.writeUInt32LE(value);
  return data;
}

// Keep the original PNG buffers so editing one clip preserves the other clips exactly.
function readAtlas(data) {
  let offset = 0;
  function take(n) {
    assert(n > 0 && n <= data.length - offset, 'Truncated NAI2 atlas');
    offset += n;
    return data.subarray(offset - n, offset);
  }
  const word = () => take(4).readUInt32LE();
  assert.equal(take(4).toString(), 'NAI2');
  const count = word();
  assert(count > 1 && count <= actions.length, 'Unknown action count');
  const clips = [];
  for (let id = 0; id < count; id++) {
    const views = word(), frames = word();
    assert(views && frames && views * frames <= data.length / 4, 'Invalid clip dimensions');
    const images = [];
    for (let i = 0; i < views * frames; i++) {
      const png = take(word());
      assert.equal(png.toString('hex', 0, 8), '89504e470d0a1a0a', 'Invalid PNG frame');
      images.push(png);
    }
    clips.push({views, frames, images});
  }
  assert.equal(take(4).toString(), 'TIP1');
  const points = word();
  assert.equal(points, clips[1].frames);
  const tips = take(points * 8);
  for (let i = 0; i < tips.length; i += 8) {
    const x = tips.readFloatLE(i), y = tips.readFloatLE(i + 4);
    assert(x > 0 && x < 60 && y < 0 && y > -60, 'Invalid fingertip projection');
  }
  assert.equal(offset, data.length, 'Unexpected trailing data');
  return {clips, tips};
}

function encodeAtlas({clips, tips}) {
  assert.equal(clips.length, actions.length, 'Missing actions. Run a full bake.');
  const data = [Buffer.from('NAI2'), integer(clips.length)];
  for (const [id, spec] of actions.entries()) {
    const clip = clips[id];
    assert(clip && clip.views === spec.views && clip.frames === spec.frames &&
      clip.images.length === spec.views * spec.frames, 'Rebuild ' + spec.name);
    data.push(integer(spec.views), integer(spec.frames));
    for (const png of clip.images) data.push(integer(png.length), png);
  }
  assert.equal(tips.length, actions[1].frames * 8);
  data.push(Buffer.from('TIP1'), integer(actions[1].frames), tips);
  return Buffer.concat(data);
}

module.exports = {actions, atlasPath, readAtlas, encodeAtlas};
