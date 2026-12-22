---
name: task-to-pr
description: "Completes one or more tasks. Creates one tested and reviewed pull request for each task. Use to implement, build, fix, or deliver tasks, tickets, pull requests, or a milestone."
user-invocable: true
argument-hint: "<tasks, tickets, pull requests, or milestone>"
---

# Task to PR

Review the tasks you were given. Decide the order and which tasks can run at the same time. Make a short plan.

Complete each task in two phases. Keep working without waiting for the user while any task can make progress.

Independent tasks may start together. Start a dependent task after every prerequisite has an open pull request, an independent `/review` verdict of `Approve`, and no known blocking finding. Stack dependent work on the prerequisite branch. If several unmerged prerequisites feed one task, stack those prerequisite branches in dependency order before branching the dependent task. When a prerequisite branch or pull request base changes, update every dependent branch to that reviewed state and repeat `/test` and `/review`. Retarget each stacked pull request to the default branch after its prerequisite merges, then repeat the proof against that base.

## Phase 1: Build the code

1. Create or reuse a branch and worktree for the task. Start independent work from the latest default branch and dependent work from its reviewed prerequisite or stacked base.
2. Write the code. For a logic change go red first, one vertical slice at a time: write the test for the next behavior, run it and see it fail for the reason it names, then write only enough code to pass it. Refactor once green. Keep the red run: it is part of the proof.
3. Use `/test` to prove the task works, affected failures are handled, and refactors preserve behavior.
4. An agent leaves the change in the working tree and names its files: the main session commits by file names.
5. The main session pushes the branch and creates or updates one pull request on GitHub, by the owner's word. The body lists the changes from the diff.
6. Use `/review` with a fresh subagent that did not write the code, when the change alters logic, module boundaries, interfaces, access, data or security. Text, configuration, a constant and style are proven by `/test`.
7. Fix valid problems, then repeat the proof of what the fix touched.

## Phase 2: Pass the automated checks

1. Use the GitHub CLI to wait for CI and automated code review when the repository uses them.
2. Fix failures caused by your changes and valid review findings.
3. If a fix needs a product or technical decision that the task does not contain, stop that task and report the missing decision.
4. After changing code, repeat `/test` and `/review`.
5. If the code changed, the main session commits and pushes it and updates the pull request.
6. Reply to every automated review finding. Say what you changed or why you made no change. Resolve the thread when it is fully addressed.
7. Wait for the automated checks again.
8. Repeat until all available checks pass and the automated review has no unresolved findings.

If the user asked you to merge the pull requests, merge them in dependency order after their automated checks pass, the final `/review` verdict is `Approve`, required approvals are present, and no review thread is unresolved. Automatic skill selection is not merge authority. After each prerequisite merges, retarget its dependents to the default branch, update them to that base, and repeat `/test`, `/review`, CI, and automated review before merging them. Never bypass repository rules.

Continue with every task that can make progress. Stop when every task has a pull request with all available checks passing and no unresolved automated review findings. When merge was requested, stop only after every in-scope pull request is merged. If no remaining task can move forward, explain what is needed.
