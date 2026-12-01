#!/usr/bin/env node
/**
 * Hook: right after `gh pr merge` the session is told what the merge still
 * owes, in the same turn: the run on dev, the ancestor check and the cleanup
 * of the branch. Each of the three was left undone after a merge and found by
 * the owner: a red dev nobody looked at, a merged branch still in the app's
 * pull request pane.
 *
 * PostToolUse, so it cannot stop anything: the merge has happened. Exit 2
 * hands stderr to the session as a note on the call.
 */

const { commandSegments, stripHeredocBodies } = require('./block-dangerous-git');

// The command at the start of a segment, so a search for the phrase stays quiet.
// Before it may stand the opening brace of a PowerShell `if ($?) { ... }` block
// and the call operator `&`; between gh and pr, the repository flag.
const MERGE = /^[{&\s]*gh\s+(?:(?:-R|--repo)(?:\s+|=)\S+\s+)?pr\s+merge\b/i;

const REMINDER = [
  'PR слит. В этот же ход, до ответа владельцу:',
  '1. Прогон dev: gh run list --branch dev --limit 1. Красный разобрать сразу, сбой GitHub перезапустить: gh run rerun --failed.',
  '2. Слияние проверить: коммит слияния в origin/dev, ветка его предок.',
  '3. Убрать следы ветки: ветку локально и на GitHub, worktree, PR в панели приложения.',
].join('\n');

/** The reminder after this call, or null when the call merged nothing. */
function afterMergeReminder(data) {
  if (data.tool_name !== 'Bash' && data.tool_name !== 'PowerShell') return null;
  const command = data.tool_input?.command;
  if (typeof command !== 'string') return null;
  const segments = commandSegments(stripHeredocBodies(command));
  return segments.some((segment) => MERGE.test(segment)) ? REMINDER : null;
}

module.exports = { afterMergeReminder };

// As a hook it reads JSON on stdin; as a module it hands afterMergeReminder to the test.
if (require.main === module) {
  let input = '';

  process.stdin.setEncoding('utf8');
  process.stdin.on('data', (chunk) => (input += chunk));
  process.stdin.on('end', () => {
    let reminder = null;
    try {
      reminder = afterMergeReminder(JSON.parse(input));
    } catch {
      console.error('remind-after-merge: не удалось разобрать ввод хука');
      process.exit(0);
    }
    if (reminder) {
      console.error(reminder);
      process.exit(2);
    }
    process.exit(0);
  });
}
