# Copilot SWE Agent

A GitHub Action that runs the Copilot software engineering agent with robust rate-limit handling.

## Overview

This action provides a Copilot agent implementation that properly handles HTTP 429 (Too Many Requests) responses from the Copilot API. It implements:

- **Retry-After header support**: When the API returns a `Retry-After` header, the agent respects that timing
- **Exponential backoff**: When no `Retry-After` header is present, uses exponential backoff with jitter
- **Configurable retry attempts**: Default of 4 attempts, configurable via inputs
- **Request ID logging**: Logs request IDs for debugging rate-limit issues

## Prerequisites

### COPILOT_TOKEN Secret (Required)

**This action requires a `COPILOT_TOKEN` secret to be configured in your repository.**

To set up the secret:

1. Go to your repository's **Settings** → **Secrets and variables** → **Actions**
2. Click **New repository secret**
3. Name: `COPILOT_TOKEN`
4. Value: Your personal Copilot token or PAT (Personal Access Token) from an account with an upgraded Copilot plan

> **Important**: The action will NOT run unless the `COPILOT_TOKEN` secret is configured. This prevents unnecessary API calls that would fail due to missing authentication.

### Why is this required?

A recent Actions run (job ID: 56710724863) failed with repeated 429 errors from the Copilot API. To prevent:
- Wasting CI minutes on failing requests
- Accumulating rate-limit violations
- Confusing build failures

The workflow gates the Copilot agent step so it only runs when a valid token is provided.

## Usage

### In a GitHub Actions Workflow

```yaml
name: Copilot Agent

on:
  push:
    branches: [main]

jobs:
  copilot:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      
      # NOTE: This step only runs if COPILOT_TOKEN secret is configured.
      # Without the token, the Copilot agent cannot authenticate and would
      # fail with 429 errors or authentication failures. Configure the
      # COPILOT_TOKEN secret in repository settings to enable this step.
      - name: Run Copilot SWE Agent
        if: ${{ secrets.COPILOT_TOKEN != '' }}
        uses: ./dynamic/copilot-swe-agent/copilot
        with:
          copilot-token: ${{ secrets.COPILOT_TOKEN }}
        env:
          COPILOT_TOKEN: ${{ secrets.COPILOT_TOKEN }}
```

### Inputs

| Input | Required | Default | Description |
|-------|----------|---------|-------------|
| `copilot-token` | Yes | - | Copilot API token for authentication |
| `max-attempts` | No | `4` | Maximum retry attempts for rate-limited requests |
| `base-delay-ms` | No | `1000` | Base delay in milliseconds for exponential backoff |
| `max-delay-ms` | No | `60000` | Maximum delay in milliseconds between retries |

### Outputs

| Output | Description |
|--------|-------------|
| `result` | Result of the agent execution |

## Rate Limiting Behavior

When the agent encounters a rate limit (HTTP 429):

1. **Check for Retry-After header**: If present, wait for the specified duration
2. **Exponential backoff**: If no header, calculate delay as `min(2^attempt * baseDelay, maxDelay)` with jitter
3. **Log warnings**: Each retry logs a warning with the request ID (if available)
4. **Fail gracefully**: After max attempts, fails with a clear error message

### Example logs

```
[RequestId: abc123] Rate limited (429). Retry-After header suggests waiting 30000ms. Attempt 1/4.
[RequestId: abc123] Rate limited (429). Using exponential backoff: waiting 4230ms. Attempt 2/4.
[RequestId: abc123] All 4 retry attempts exhausted. Giving up.
```

## Local Development

For local development and testing, set the `COPILOT_TOKEN` environment variable:

```bash
export COPILOT_TOKEN="your-token-here"
cd dynamic/copilot-swe-agent/copilot
npm install
node index.js
```

## Troubleshooting

### "COPILOT_TOKEN is required but was not provided"

The action requires a valid Copilot token. Make sure you've:
1. Created a `COPILOT_TOKEN` secret in your repository settings
2. The secret has a valid token value (not empty)
3. The workflow has permission to access secrets

### "Rate limit exceeded" errors

If you see rate limit errors despite having the token configured:
1. Verify your Copilot plan supports the request volume
2. Consider increasing `base-delay-ms` and `max-delay-ms` values
3. Reduce the frequency of workflow runs
4. Check if multiple workflows are using the same token concurrently

### Step is being skipped

If the Copilot agent step shows as "skipped" in your workflow:
1. This is expected behavior when `COPILOT_TOKEN` is not configured
2. Add the `COPILOT_TOKEN` secret to enable the step
3. The skip is intentional to prevent failing API calls

## License

MIT
