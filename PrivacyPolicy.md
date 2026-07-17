# Privacy Policy

**Last updated:** May 14, 2026

## Overview

Insait Edit ImageCreator ("the Application") is a free, non-commercial AXAML-based image and icon generator. This Privacy Policy explains how the Application handles your data.

## Data Collection and Use

The Application **does not collect, store, or transmit any personal data** to external servers, except as described below.

### Local Data Storage

The Application stores the following data locally on your device:

- **Recent projects list** — stored in `%APPDATA%\InsaitEditImageCreator\recent_projects.json`
- **Application settings** (language preference, editor configuration, tool paths) — stored locally via LiteDB encrypted database in `%APPDATA%\InsaitEditImageCreator\`
- **EULA acceptance status**

This data never leaves your device.

### GitHub Integration

The Application offers optional GitHub integration (OAuth login, repository management). When you choose to sign in with GitHub:

- Authentication is handled via the GitHub OAuth flow
- The Application uses the Octokit library to communicate with GitHub's public API
- No credentials, tokens, or GitHub account data are transmitted to any third party other than GitHub itself
- You can revoke access at any time via your GitHub account settings

### GitHub Copilot CLI Integration

The optional GitHub Copilot CLI feature communicates directly between your local GitHub CLI installation and GitHub's Copilot servers. The Application does not intercept, log, or store any prompts or responses from Copilot CLI.

### Error Logging

The Application does not include any telemetry, crash reporting, or analytics services.

## Third-Party Services

The Application may communicate with the following third-party services only when you explicitly use their features:

- **GitHub API** (api.github.com) — when using Git/GitHub features
- **GitHub Copilot CLI** — when using AI assistance features

No third-party services receive any personal data from the Application beyond what is necessary for the feature you are actively using.

## Data Security

All locally stored data is kept in your user profile directory within Windows. The LiteDB database used for settings storage is encrypted. No data is transmitted over the network unless you explicitly perform an action that requires it (e.g., pushing a Git commit).

## Children's Privacy

The Application is a development and design tool. It does not knowingly collect any data from children under the age of 13.

## Changes to This Privacy Policy

We may update this Privacy Policy from time to time. Changes will be posted within the Application.

## Contact

If you have any questions about this Privacy Policy, please open an issue at:

https://github.com/Developer3421/Insait_Edit_ImageCreator
