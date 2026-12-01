#!/usr/bin/env node
/**
 * Checks the hook both ways: a new file outside the three places is refused,
 * a file inside any of them passes.
 * Run: node .claude/hooks/block-stray-files.test.js
 */

const { findStrayFile } = require('./block-stray-files.js');

const PLACES = {
  project: 'D:\\Projects\\Web\\dm3',
  home: 'C:\\Users\\Owner',
  temp: 'C:\\Users\\Owner\\AppData\\Local\\Temp',
};

const write = (filePath, cwd = 'D:\\Projects\\Web\\dm3') => ({
  tool_name: 'Write',
  tool_input: { file_path: filePath },
  cwd,
});

const BLOCK = [
  [write('D:/Projects/Web/cleanup-report.md'), 'a report next to the project'],
  [write('D:\\Projects\\Web\\dm3-notes\\plan.md'), 'a folder whose name only starts like the project'],
  [write('D:/Users/Owner/Downloads/frames/row.png'), 'the owner screenshots folder'],
  [write('C:/Users/Owner/AppData/Local/Temp/report.md'), 'the temp folder outside the scratchpads'],
  [write('C:/Users/Owner/Desktop/x.cjs'), 'the desktop'],
  [write('../plan.md'), 'a relative path that climbs out of the project'],
];

const PASS = [
  [write('D:/Projects/Web/dm3/src/DM.Web.Client/src/x.ts'), 'a file of the product'],
  [write('d:/projects/web/DM3/docs/x.md'), 'the project in another letter case'],
  [write('D:/Projects/Web/dm3/.claude/worktrees/b/src/x.ts'), 'a branch worktree'],
  [write('C:/Users/Owner/.claude/projects/D--Projects-Web-dm3/memory/PLAN.md'), 'the memory'],
  [write('C:\\Users\\Owner\\AppData\\Local\\Temp\\claude\\abc\\scratchpad\\r.md'), 'the scratchpad'],
  [write('docs/x.md'), 'a relative path inside the project'],
  [{ tool_name: 'Edit', tool_input: { file_path: 'D:/Projects/Web/x.md' } }, 'an edit makes no new file'],
  [{ tool_name: 'Write', tool_input: {} }, 'no path to judge'],
];

let failures = 0;

for (const [data, why] of BLOCK) {
  const blocked = findStrayFile(data, PLACES) !== null;
  console.log(`${blocked ? 'ok   ' : 'ПЛОХО'} блок    :: ${data.tool_input.file_path}   (${why})`);
  if (!blocked) failures++;
}

for (const [data, why] of PASS) {
  const blocked = findStrayFile(data, PLACES) !== null;
  console.log(`${blocked ? 'ПЛОХО' : 'ok   '} пропуск :: ${data.tool_input.file_path}   (${why})`);
  if (blocked) failures++;
}

console.log(`\nвсего ${BLOCK.length + PASS.length}, расхождений ${failures}`);
process.exit(failures === 0 ? 0 : 1);
