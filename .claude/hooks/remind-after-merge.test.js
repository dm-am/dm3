#!/usr/bin/env node
/**
 * Checks the hook both ways: a merge of a pull request brings the reminder,
 * any other command and a mention of the merge in text do not.
 * Run: node .claude/hooks/remind-after-merge.test.js
 */

const { afterMergeReminder } = require('./remind-after-merge.js');

const call = (tool, command) => ({ tool_name: tool, tool_input: { command } });

const REMIND = [
  [call('Bash', 'gh pr merge 42 --squash'), 'the merge itself'],
  [call('PowerShell', 'gh pr merge 42 --squash --delete-branch'), 'the same from PowerShell'],
  [call('Bash', 'cd "D:/x" && gh pr merge 7 --squash --subject "fix: x"'), 'after a separator'],
  [call('Bash', 'gh  pr  merge  7'), 'extra spaces'],
  [call('PowerShell', 'cd "D:/x"; if ($?) { gh pr merge 42 --squash }'), 'the PowerShell chain'],
  [call('PowerShell', '& gh pr merge 1'), 'the call operator'],
  [call('Bash', 'gh -R dm-am/dm3 pr merge 1'), 'the repository flag'],
  [call('Bash', 'gh --repo dm-am/dm3 pr merge 1'), 'the long repository flag'],
  [call('Bash', 'gh --repo=dm-am/dm3 pr merge 1'), 'the repository flag with ='],
];

const QUIET = [
  [call('Bash', 'gh pr view 42'), 'another gh command'],
  [call('Bash', 'gh pr checks 42 --watch'), 'waiting for the checks'],
  [call('Bash', 'grep -rn "gh pr merge" docs/'), 'the command mentioned in a search'],
  [call('Bash', 'git merge --ff-only origin/dev'), 'a local merge'],
  [{ tool_name: 'Write', tool_input: { file_path: 'x.md' } }, 'another tool'],
];

let failures = 0;

for (const [data, why] of REMIND) {
  const reminded = afterMergeReminder(data) !== null;
  console.log(`${reminded ? 'ok   ' : 'ПЛОХО'} напомнить :: ${data.tool_input.command}   (${why})`);
  if (!reminded) failures++;
}

for (const [data, why] of QUIET) {
  const reminded = afterMergeReminder(data) !== null;
  console.log(`${reminded ? 'ПЛОХО' : 'ok   '} молчать    :: ${JSON.stringify(data.tool_input)}   (${why})`);
  if (reminded) failures++;
}

console.log(`\nвсего ${REMIND.length + QUIET.length}, расхождений ${failures}`);
process.exit(failures === 0 ? 0 : 1);
