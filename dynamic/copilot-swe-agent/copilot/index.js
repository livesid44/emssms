/**
 * Copilot SWE Agent - Main Entry Point
 * 
 * This action runs the Copilot software engineering agent with robust
 * retry/backoff logic to handle API rate limiting (HTTP 429 responses).
 * 
 * Required secret: COPILOT_TOKEN
 * 
 * The action will:
 * 1. Authenticate with the Copilot API using the provided token
 * 2. Handle rate limiting with exponential backoff
 * 3. Retry failed requests with configurable attempts
 * 4. Log warnings and errors with request IDs for debugging
 */

const core = require('@actions/core');
const { createHttpClient, DEFAULT_CONFIG } = require('./lib/httpRetry');

/**
 * Main action entry point
 */
async function run() {
  try {
    // Get inputs
    const token = core.getInput('copilot-token', { required: true });
    const maxAttempts = parseInt(core.getInput('max-attempts') || DEFAULT_CONFIG.maxAttempts, 10);
    const baseDelayMs = parseInt(core.getInput('base-delay-ms') || DEFAULT_CONFIG.baseDelayMs, 10);
    const maxDelayMs = parseInt(core.getInput('max-delay-ms') || DEFAULT_CONFIG.maxDelayMs, 10);

    // Validate token
    if (!token || token.trim() === '') {
      throw new Error(
        'COPILOT_TOKEN is required but was not provided. ' +
        'Please add the COPILOT_TOKEN secret to your repository settings. ' +
        'See the action README for more details.'
      );
    }

    // Create HTTP client with retry logic
    const httpClient = createHttpClient({
      maxAttempts,
      baseDelayMs,
      maxDelayMs,
      headers: {
        'Authorization': `Bearer ${token}`,
        'Content-Type': 'application/json',
        'User-Agent': 'copilot-swe-agent/1.0.0'
      }
    });

    core.info('Copilot SWE Agent initialized with retry configuration:');
    core.info(`  Max attempts: ${maxAttempts}`);
    core.info(`  Base delay: ${baseDelayMs}ms`);
    core.info(`  Max delay: ${maxDelayMs}ms`);

    // Example: Make a health check request to validate connectivity
    // This is a placeholder - actual implementation would depend on Copilot API endpoints
    core.info('Copilot SWE Agent ready for API calls.');
    
    // Export the HTTP client for use by other parts of the action
    // In a real implementation, this would be used to make actual API calls
    core.setOutput('result', 'Agent initialized successfully');

  } catch (error) {
    // Log the full error for debugging
    core.error(`Copilot SWE Agent failed: ${error.message}`);
    
    if (error.statusCode === 429) {
      core.setFailed(
        `Rate limit exceeded. The Copilot API returned HTTP 429. ` +
        `This may indicate your account's rate limit has been exceeded. ` +
        `Please try again later or upgrade your Copilot plan. ` +
        `Error: ${error.message}`
      );
    } else {
      core.setFailed(error.message);
    }
  }
}

// Export for testing
module.exports = { run };

// Run the action
run();
