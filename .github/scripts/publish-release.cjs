const fs = require('node:fs/promises');
const crypto = require('node:crypto');
const path = require('node:path');

module.exports = async function publish({ github, context, core }) {
  const { owner, repo } = context.repo;
  const versionFile = await fs.readFile('IFCBatch/AppVersion.cs', 'utf8');
  const version = versionFile.match(/public const string Version="(\d+\.\d+\.\d+)"/)?.[1];
  if (!version) throw new Error('Cannot read application version.');
  const tag = `v${version}`;
  if (context.ref.startsWith('refs/tags/') && context.ref !== `refs/tags/${tag}`) {
    throw new Error('Tag must match AppVersion.cs.');
  }
  const body = await fs.readFile(`.github/release-notes/${tag}.md`, 'utf8');
  const root = path.join('IFCBatch_Distribution', version);
  const files = ['IFC Export Setup.exe', 'IFC Export Portable.zip', 'SHA256SUMS.txt'];
  const assets = await Promise.all(files.map(async name => {
    const data = await fs.readFile(path.join(root, name));
    // GitHub normalizes spaces in asset names to dots. Use those names explicitly.
    return { name: name.replace(/ /g, '.'), sourceName: name, data, sha256: crypto.createHash('sha256').update(data).digest('hex') };
  }));
  const sums = new Map(assets[2].data.toString('utf8').replace(/^\uFEFF/, '').split(/\r?\n/)
    .filter(line => line.trim()).map(line => {
      const match = line.match(/^([a-f0-9]{64})\s{2}(.+)$/i);
      if (!match) throw new Error('Invalid SHA256SUMS.txt.');
      return [match[2], match[1].toLowerCase()];
    }));
  for (const asset of assets.slice(0, 2)) {
    if (sums.get(asset.sourceName) !== asset.sha256) throw new Error(`Checksum mismatch: ${asset.name}`);
  }
  assets[2].data = Buffer.from(assets.slice(0, 2).map(asset => `${asset.sha256.toUpperCase()}  ${asset.name}`).join('\n') + '\n');
  assets[2].sha256 = crypto.createHash('sha256').update(assets[2].data).digest('hex');

  let release;
  try {
    release = (await github.rest.repos.getReleaseByTag({ owner, repo, tag })).data;
  } catch (error) {
    if (error.status !== 404) throw error;
  }
  // Publish only after every asset is present. Existing published binaries are immutable.
  if (!release) {
    release = (await github.rest.repos.createRelease({
      owner, repo, tag_name: tag, target_commitish: context.sha,
      name: `IFC Export ${version}`, body, draft: true, prerelease: false
    })).data;
  }
  const existing = await github.paginate(github.rest.repos.listReleaseAssets, {
    owner, repo, release_id: release.id, per_page: 100
  });
  let metadataChanged = false;
  for (const asset of assets) {
    const previous = existing.find(item => item.name === asset.name);
    if (previous) {
      const matches = previous.size === asset.data.length && (!previous.digest || previous.digest === `sha256:${asset.sha256}`);
      if (matches) continue;
      if (asset.name !== 'SHA256SUMS.txt') throw new Error(`Existing release asset differs: ${asset.name}. Use a new version.`);
      // Repair derived checksum filenames only after both immutable binaries were verified.
      await github.rest.repos.deleteReleaseAsset({ owner, repo, asset_id: previous.id });
      metadataChanged = true;
    }
    if (!release.draft && asset.name !== 'SHA256SUMS.txt') throw new Error(`Published release is missing ${asset.name}. Use a new version.`);
    if (!release.draft) metadataChanged = true;
    const uploaded = (await github.rest.repos.uploadReleaseAsset({
      owner, repo, release_id: release.id, name: asset.name, data: asset.data,
      headers: { 'content-type': 'application/octet-stream', 'content-length': String(asset.data.length) }
    })).data;
    if (uploaded.size !== asset.data.length ||
        (uploaded.digest && uploaded.digest !== `sha256:${asset.sha256}`)) {
      throw new Error(`Uploaded asset verification failed: ${asset.name}`);
    }
  }
  if (release.draft || metadataChanged) {
    release = (await github.rest.repos.updateRelease({
      owner, repo, release_id: release.id, body, draft: false, prerelease: false, make_latest: 'true'
    })).data;
  }
  core.setOutput('release_url', release.html_url);
  core.info(`Published ${release.html_url}`);
};
