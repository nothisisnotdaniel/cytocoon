# 010 CI workflow runs build and tests on every push

As the player, I want cI workflow runs build and tests on every push.

Category: ci

## What

Add a GitHub Actions workflow in .github/workflows/ that runs on every push and pull request to develop and main, and runs the adapter commands `python3 adapter.py build` and `python3 adapter.py test` (and the replays if they fit the runner time). It must give a pass or fail result that `job.py ci` can wait for.

## Why

Job 051 merged and pushed c26036b, but `job.py ci` waited 480 s and timed out (exit 5) because the repo only has the nightly backlog-export workflow, so no run starts on a push. Without a push workflow no merge is checked on GitHub.

## Notes

- The engine needs a licence on the runner: the user adds the secrets the workflow names (never committed). Without them the workflow must skip with a clear notice, not fail.
- A macOS runner may be needed for the iOS target; Linux is fine for build and tests if the engine allows it.
