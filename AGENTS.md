# Git workflow

- Check the current branch and `git status` before starting work. Use the local `develop` branch for development and track `origin/developer`.
- Fetch and review remote changes before integrating them. Choose a synchronization method that preserves work in progress.
- Commit each feature, fix, or refactor as a logical unit. Use Conventional Commits for commit messages.
- Preserve the user's existing changes and commit history.
- Check staged files for secrets before committing. Keep tokens, passwords, API keys, and local credentials out of Git.
- Report the changes and the corresponding commits when work is complete.
- For every game development update, run the relevant tests, commit on `develop` once they pass, and push with `git push origin develop:developer`. The user's standing request authorizes these pushes to `origin/developer`. Verify the remote branch contains the update before reporting completion.
- Reserve `origin/main` for Netlify production releases. Update it only after an explicit release request such as “출시해줘”. Review the verified `origin/developer` commits, integrate them into `main` while preserving its history, verify the remote update, and resume development on `develop`.
- Push for other work only when the user explicitly requests it.
- Obtain explicit approval before running a destructive Git command, such as `git push --force` or `git reset --hard`.

# 3D asset production and in-game verification

- Author and revise all game art in Blender, including natural objects, terrain and landmarks, characters, props, buildings, facilities, vehicles, and their parts. Keep editable Blender sources or reproducible Blender scripts and export the assets using the project's existing pipeline.
- Use Unity for importing and assembling Blender assets in the live game, materials and rendering integration, collision and interaction setup, gameplay, and validation. Create the authored visible geometry in Blender.
- Before modeling, review the current user brief, the relevant Hwayang revision slides and provided photographs or video. Actively search the web for visual references that fill gaps. Prefer primary sources, site photography and manufacturer references. Record source links and what the images establish. Flag any dimensions or hidden details that had to be inferred. Keep references local unless the rights permit redistribution.
- Match observed scale, silhouette, proportions, materials, wear and small details. Check several views at player height and at close range. For real locations and objects, preserve the distinguishing features visible in references. For approved character designs, preserve the supplied design and match its proportions and details.
- Integrate each development increment into the scene or prefab actually used by the game. Verify the result in game through the normal entry point and test affected collisions, traversability and interactions. Keep review scenes for comparison and use the Git workflow above for verified game changes. Record what was integrated, what passed and any outstanding gaps. Treat user visual approval as a separate status from an internal validation pass.
