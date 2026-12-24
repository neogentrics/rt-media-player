// Copies the shared Recon themes into the app at a pinned tag, and writes the lock file the
// drift test checks. Run on a computer that has the recon-theme repository:
//
//   node scripts/theme-sync.mjs ../recon-theme v0.7.1
//
// The app reads the CSS itself, so there is nothing else to generate. Never edit the copy.
import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { mkdirSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const [source, tag] = process.argv.slice(2);
if (!source || !tag) {
  console.error('usage: node scripts/theme-sync.mjs <recon-theme folder> <tag>');
  process.exit(1);
}

const target = join(dirname(fileURLToPath(import.meta.url)), '..', 'src', 'ReconMediaPlayer.Core', 'Theming', 'recon');
const git = (...args) => execFileSync('git', ['-C', source, ...args], { encoding: 'utf8', maxBuffer: 1 << 24 });
const commit = git('rev-parse', `${tag}^{commit}`).trim();

mkdirSync(target, { recursive: true });
const files = {};
// crystal-colors.json and crystal.json are Crystal and the clearer buttons as numbers; the app cannot read the CSS for them.
for (const name of ['theme.css', 'themes.json', 'crystal.json', 'crystal-colors.json', 'fonts.json', 'shell-colors.json', 'foil.svg']) {
  const text = git('show', `${commit}:theme/${name}`).replace(/\r\n/g, '\n');
  writeFileSync(join(target, name), text);
  files[name] = createHash('sha256').update(text).digest('hex');
}
// The typefaces: Avalonia cannot read woff2, so the "fonts-native" group, static Regular and Bold
// as ttf or otf, each with its licence. They are embedded as app resources (Assets/fonts).
const fontsTarget = join(target, '..', '..', '..', 'ReconMediaPlayer.App', 'Assets', 'fonts');
rmSync(fontsTarget, { recursive: true, force: true });
const modules = JSON.parse(git('show', `${commit}:modules.json`));
const fonts = {};
for (const file of modules['fonts-native'].files) {
  if (file === 'fonts.json') continue;
  const folder = join(fontsTarget, dirname(file.replace('fonts-native/', '')));
  mkdirSync(folder, { recursive: true });
  const bytes = execFileSync('git', ['-C', source, 'show', `${commit}:theme/${file}`], { maxBuffer: 1 << 26 });
  writeFileSync(join(fontsTarget, file.replace('fonts-native/', '')), bytes);
  fonts[file.replace('fonts-native/', '')] = createHash('sha256').update(bytes).digest('hex');
}
writeFileSync(join(target, 'theme.lock'), `${JSON.stringify({ tag, commit, files, fonts }, null, 2)}\n`);
console.log(`Took ${tag} (${commit.slice(0, 7)})`);
