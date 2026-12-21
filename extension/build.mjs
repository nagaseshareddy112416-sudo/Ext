import * as esbuild from 'esbuild';
import fs from 'node:fs';
import path from 'node:path';

const dist = path.resolve('dist');
fs.rmSync(dist, { recursive: true, force: true });
fs.mkdirSync(path.join(dist, 'ui'), { recursive: true });

await esbuild.build({
  entryPoints: {
    background: 'src/background/background.ts',
    content: 'src/content/content.ts',
    'page-hook': 'src/content/page-hook.ts',
    'ui/sidepanel': 'src/ui/sidepanel.ts',
    'ui/popup': 'src/ui/popup.ts'
  },
  bundle: true,
  outdir: dist,
  format: 'esm',
  target: 'chrome120'
});

fs.copyFileSync('manifest.json', path.join(dist, 'manifest.json'));
fs.copyFileSync('src/ui/sidepanel.html', path.join(dist, 'ui/sidepanel.html'));
fs.copyFileSync('src/ui/popup.html', path.join(dist, 'ui/popup.html'));
console.log('Extension built cleanly to extension/dist/');
