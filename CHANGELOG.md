## [unreleased]

### 🚀 Features

- Add MEAI minimal API with date MCP tool
- Bind LLM client settings through typed options
- Add Scalar API reference
- Add SearXNG search and page inspection tools
- Add WAHA HTTP client
- Automate WAHA assistant replies
- Remove chat route and add health probes
- Add per-chat conversational context

### 🐛 Bug Fixes

- Target local MCP endpoint in development
- Truncate oversized inspected pages
- Bound web research context usage

### 🚜 Refactor

- Organize API types by responsibility
- Inject typed MCP options through assistant service
- Move endpoint registrations to extension

### 🎨 Styling

- Code format

### ⚙️ Miscellaneous Tasks

- Configure git-cliff and conventional commits
- Enforce unused-code diagnostics
- Configure local llama.cpp development model
- Merge typed LLM options feature into develop
- Merge endpoint registration extension into develop
- Updated model id
- Merge web research tools into develop
- Configure user secrets and regex generation
- Merge WAHA assistant integration into develop
- Move API project under src
- Merge conversation context feature
- Remove Dockerfile container build
