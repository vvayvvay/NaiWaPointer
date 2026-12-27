const {test} = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const {actions, atlasPath, readAtlas, encodeAtlas} = require('./atlas.cjs');
const data = fs.readFileSync(atlasPath);

test('the shipped atlas matches the action list and round-trips unchanged', () => {
  const atlas = readAtlas(data);
  assert.equal(new Set(actions.map(a => a.name)).size, actions.length);
  assert(encodeAtlas(atlas).equals(data));
});

test('action IDs agree across the generator and desktop clients', () => {
  const read = file => fs.readFileSync(path.resolve(__dirname, '../../platforms', file), 'utf8');
  const windows = read('windows/src/Motion.cs').match(/enum Act\s*\{([^}]+)\}/)[1];
  const mac = read('macos/Sources/Motion.swift').match(/enum Action:[^{]+\{\s*case ([^\n]+)/)[1];
  const names = actions.map(a => a.name);
  assert.deepEqual(windows.split(',').map(s => s.trim()), names);
  assert.deepEqual(mac.split(',').map(s => s.trim()), names.map(s => s[0].toLowerCase() + s.slice(1)));
});

test('truncation, bad fingertip data and missing frames are rejected', () => {
  assert.throws(() => readAtlas(data.subarray(0, -1)), /Truncated/);
  const broken = Buffer.from(data);
  broken.writeFloatLE(NaN, broken.length - 4);
  assert.throws(() => readAtlas(broken), /projection/);
  const atlas = readAtlas(data);
  atlas.clips[0].images.pop();
  assert.throws(() => encodeAtlas(atlas), /Rebuild Idle/);
});
