const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs/promises');
const crypto = require('node:crypto');
const vm = require('node:vm');
const publish = require('./publish-release.cjs');
const version = require('node:fs').readFileSync('IFCBatch/AppVersion.cs', 'utf8').match(/public const string Version="([\d.]+)"/)[1];

function mock(options = {}) {
  const calls = [];
  const release = { id: 1, draft: true, html_url: `https://github.com/PonyLab/IFC-Export-External/releases/tag/v${version}`, ...options.release };
  const github = {
    rest: { repos: {
      getReleaseByTag: async () => { calls.push('get'); if (!options.release) throw Object.assign(new Error('Not found'), { status: 404 }); return { data: release }; },
      createRelease: async args => { assert.equal(args.draft, true); calls.push('create-draft'); return { data: release }; },
      listReleaseAssets: () => {},
      deleteReleaseAsset: async () => { calls.push('delete-checksums'); },
      uploadReleaseAsset: async args => {
        calls.push(`upload:${args.name}`);
        return { data: { size: args.data.length, digest: `sha256:${crypto.createHash('sha256').update(args.data).digest('hex')}` } };
      },
      updateRelease: async args => { assert.equal(args.draft, false); calls.push('publish'); return { data: { ...release, draft: false } }; }
    } },
    paginate: async () => options.assets || []
  };
  return {
    calls,
    args: { github, context: { repo: { owner: 'PonyLab', repo: 'IFC-Export-External' }, ref: options.ref || 'refs/heads/main', sha: 'test-commit' }, core: { setOutput: () => {}, info: () => {} } }
  };
}

async function assets() {
  const result = await Promise.all(['IFC Export Setup.exe', 'IFC Export Portable.zip', 'SHA256SUMS.txt'].map(async name => {
    const data = await fs.readFile(`IFCBatch_Distribution/${version}/${name}`);
    return { name: name.replace(/ /g, '.'), size: data.length, digest: `sha256:${crypto.createHash('sha256').update(data).digest('hex')}` };
  }));
  const checksums = Buffer.from(result.slice(0, 2).map(asset => `${asset.digest.slice(7).toUpperCase()}  ${asset.name}`).join('\n') + '\n');
  result[2].size = checksums.length; result[2].digest = `sha256:${crypto.createHash('sha256').update(checksums).digest('hex')}`;
  return result;
}

test('verifies real packages and uploads all assets before publishing', async () => {
  const state = mock(); await publish(state.args);
  assert.deepEqual(state.calls, ['get', 'create-draft', 'upload:IFC.Export.Setup.exe', 'upload:IFC.Export.Portable.zip', 'upload:SHA256SUMS.txt', 'publish']);
});
test('resumes an incomplete draft without re-uploading a verified asset', async () => {
  const state = mock({ release: { draft: true }, assets: (await assets()).slice(0, 1) }); await publish(state.args);
  assert.deepEqual(state.calls, ['get', 'upload:IFC.Export.Portable.zip', 'upload:SHA256SUMS.txt', 'publish']);
});
test('leaves an existing published version unchanged', async () => {
  const state = mock({ release: { draft: false }, assets: await assets() }); await publish(state.args);
  assert.deepEqual(state.calls, ['get']);
});
test('rejects different existing assets instead of replacing a published binary', async () => {
  const previous = await assets(); previous[0].digest = 'sha256:wrong';
  const state = mock({ release: { draft: false }, assets: previous });
  await assert.rejects(publish(state.args), /Existing release asset differs/);
  assert.deepEqual(state.calls, ['get']);
});
test('repairs checksum metadata without replacing published binaries', async () => {
  const previous = await assets(); previous[2].digest = 'sha256:old-filenames'; previous[2].id = 123;
  const state = mock({ release: { draft: false }, assets: previous }); await publish(state.args);
  assert.deepEqual(state.calls, ['get', 'delete-checksums', 'upload:SHA256SUMS.txt', 'publish']);
});
test('rejects a mismatched tag before any API call', async () => {
  const state = mock({ ref: 'refs/tags/v0.0.0' }); await assert.rejects(publish(state.args), /Tag must match/);
  assert.deepEqual(state.calls, []);
});
test('rejects a bad checksum before creating a draft', async () => {
  const source = await fs.readFile('.github/scripts/publish-release.cjs', 'utf8');
  const module = { exports: {} };
  vm.runInNewContext(source, { module, Buffer, require: name => name === 'node:fs/promises' ? {
    readFile: async (...args) => args[0].endsWith('SHA256SUMS.txt') ? Buffer.from(`${'0'.repeat(64)}  IFC Export Setup.exe\n`) : fs.readFile(...args)
  } : require(name) });
  const state = mock(); await assert.rejects(module.exports(state.args), /Checksum mismatch/);
  assert.deepEqual(state.calls, []);
});
