#!/usr/bin/env node
/**
 * Hook: a new file goes to one of three places only. The project holds what
 * the product needs, the memory (~/.claude) what outlives the session, the
 * scratchpad (the temp folder's claude/) everything a session works with:
 * reports, scripts, frames. A report next to the project on the disk, in the
 * owner's downloads or on the desktop is clutter he has to find and delete.
 *
 * Only Write: it is the tool that makes a new file. Edit changes a file that
 * already exists, and a shell redirect is not told apart from a command here.
 * Exit 2 = blocked, stderr goes to the agent.
 */

const os = require('os');
const path = require('path');

/** One spelling for a path: absolute, forward slashes, lower case (Windows ignores case). */
function normalize(filePath, cwd) {
  // Git Bash writes C: as /c/.
  const native = filePath.replace(/^\/([a-z])\//i, '$1:/');
  return path.win32.resolve(cwd || '', native).split('\\').join('/').toLowerCase().replace(/\/+$/, '');
}

const isInside = (target, root) => target === root || target.startsWith(root + '/');

/** Why this call makes a stray file, or null when the file lands in one of the places. */
function findStrayFile(data, places) {
  if (data.tool_name !== 'Write') return null;
  const filePath = data.tool_input?.file_path;
  if (typeof filePath !== 'string' || !filePath) return null;

  const cwd = data.cwd || places.project;
  const target = normalize(filePath, cwd);
  const roots = [places.project, path.win32.join(places.home, '.claude'), path.win32.join(places.temp, 'claude')]
    .filter(Boolean)
    .map((root) => normalize(root, cwd));
  if (roots.some((root) => isInside(target, root))) return null;

  return `файл ${filePath} вне проекта, памяти и scratchpad`;
}

module.exports = { findStrayFile };

// As a hook it reads JSON on stdin; as a module it hands findStrayFile to the test.
if (require.main === module) {
  let input = '';

  process.stdin.setEncoding('utf8');
  process.stdin.on('data', (chunk) => (input += chunk));
  process.stdin.on('end', () => {
    let data;
    try {
      data = JSON.parse(input);
    } catch {
      console.error('block-stray-files: не удалось разобрать ввод хука, вызов пропущен');
      process.exit(0);
    }
    const stray = findStrayFile(data, {
      project: process.env.CLAUDE_PROJECT_DIR || data.cwd,
      home: os.homedir(),
      temp: os.tmpdir(),
    });
    if (stray) {
      console.error(`BLOCKED: ${stray}.`);
      console.error('Нужное продукту кладется в проект, вечное в память, рабочее в scratchpad сессии.');
      process.exit(2);
    }
    process.exit(0);
  });
}
