/**
 * HTTP Retry/Backoff Helper
 * 
 * Centralizes HTTP requests to the Copilot API with retry logic that:
 * - Detects HTTP 429 responses and reads the Retry-After header
 * - Performs exponential backoff when Retry-After is absent
 * - Limits total attempts to a configurable number
 * - Logs warnings with request ID and final error if retries are exhausted
 */

const https = require('https');
const http = require('http');
const { URL } = require('url');

/**
 * Default configuration for retry behavior
 */
const DEFAULT_CONFIG = {
  maxAttempts: 4,
  baseDelayMs: 1000,
  maxDelayMs: 60000,
  jitterFactor: 0.5
};

/**
 * Sleep for a specified number of milliseconds
 * @param {number} ms - Milliseconds to sleep
 * @returns {Promise<void>}
 */
function sleep(ms) {
  return new Promise(resolve => setTimeout(resolve, ms));
}

/**
 * Calculate exponential backoff delay with jitter
 * @param {number} attempt - Current attempt number (0-based)
 * @param {number} baseDelayMs - Base delay in milliseconds
 * @param {number} maxDelayMs - Maximum delay in milliseconds
 * @param {number} jitterFactor - Jitter factor (0-1)
 * @returns {number} Delay in milliseconds
 */
function calculateBackoff(attempt, baseDelayMs, maxDelayMs, jitterFactor) {
  // Exponential backoff: wait = min(2 ** attempt * base, max) seconds
  const exponentialDelay = Math.min(Math.pow(2, attempt) * baseDelayMs, maxDelayMs);
  
  // Add jitter to prevent thundering herd
  const jitter = exponentialDelay * jitterFactor * Math.random();
  
  return Math.floor(exponentialDelay + jitter);
}

/**
 * Parse Retry-After header value
 * @param {string|null} retryAfter - The Retry-After header value
 * @returns {number|null} Delay in milliseconds, or null if not parseable
 */
function parseRetryAfter(retryAfter) {
  if (!retryAfter) {
    return null;
  }

  // Try parsing as seconds (integer)
  const seconds = parseInt(retryAfter, 10);
  if (!isNaN(seconds) && seconds >= 0) {
    return seconds * 1000;
  }

  // Try parsing as HTTP date
  const date = new Date(retryAfter);
  if (!isNaN(date.getTime())) {
    const delayMs = date.getTime() - Date.now();
    return delayMs > 0 ? delayMs : 0;
  }

  return null;
}

/**
 * Log a warning message with optional request ID
 * @param {string} message - Message to log
 * @param {string|null} requestId - Request ID if available
 */
function logWarning(message, requestId = null) {
  const prefix = requestId ? `[RequestId: ${requestId}] ` : '';
  console.warn(`${prefix}${message}`);
}

/**
 * Log an error message with optional request ID
 * @param {string} message - Message to log
 * @param {Error|null} error - Error object if available
 * @param {string|null} requestId - Request ID if available
 */
function logError(message, error = null, requestId = null) {
  const prefix = requestId ? `[RequestId: ${requestId}] ` : '';
  console.error(`${prefix}${message}`, error ? error.message : '');
}

/**
 * Make an HTTP request with promise-based response
 * @param {string} url - Full URL to request
 * @param {object} options - Request options (method, headers, etc.)
 * @param {string|Buffer|null} body - Request body
 * @returns {Promise<{statusCode: number, headers: object, body: string, requestId: string|null}>}
 */
function makeRequest(url, options = {}, body = null) {
  return new Promise((resolve, reject) => {
    const parsedUrl = new URL(url);
    const protocol = parsedUrl.protocol === 'https:' ? https : http;

    const requestOptions = {
      hostname: parsedUrl.hostname,
      port: parsedUrl.port || (parsedUrl.protocol === 'https:' ? 443 : 80),
      path: parsedUrl.pathname + parsedUrl.search,
      method: options.method || 'GET',
      headers: options.headers || {}
    };

    const req = protocol.request(requestOptions, (res) => {
      let responseBody = '';
      
      res.on('data', (chunk) => {
        responseBody += chunk;
      });
      
      res.on('end', () => {
        resolve({
          statusCode: res.statusCode,
          headers: res.headers,
          body: responseBody,
          requestId: res.headers['x-request-id'] || res.headers['x-github-request-id'] || null
        });
      });
    });

    req.on('error', (error) => {
      reject(error);
    });

    if (body) {
      req.write(body);
    }
    
    req.end();
  });
}

/**
 * Perform an HTTP request with retry logic for rate limiting
 * 
 * @param {string} url - The URL to request
 * @param {object} options - Request options
 * @param {string} [options.method='GET'] - HTTP method
 * @param {object} [options.headers={}] - HTTP headers
 * @param {string|Buffer|null} [options.body=null] - Request body
 * @param {number} [options.maxAttempts=4] - Maximum number of attempts
 * @param {number} [options.baseDelayMs=1000] - Base delay for exponential backoff
 * @param {number} [options.maxDelayMs=60000] - Maximum delay between retries
 * @param {number} [options.jitterFactor=0.5] - Jitter factor for backoff
 * @returns {Promise<{statusCode: number, headers: object, body: string, requestId: string|null}>}
 * @throws {Error} When all retry attempts are exhausted
 */
async function httpRequestWithRetry(url, options = {}) {
  const config = {
    method: options.method || 'GET',
    headers: options.headers || {},
    body: options.body || null,
    maxAttempts: options.maxAttempts ?? DEFAULT_CONFIG.maxAttempts,
    baseDelayMs: options.baseDelayMs ?? DEFAULT_CONFIG.baseDelayMs,
    maxDelayMs: options.maxDelayMs ?? DEFAULT_CONFIG.maxDelayMs,
    jitterFactor: options.jitterFactor ?? DEFAULT_CONFIG.jitterFactor
  };

  let lastError = null;
  let lastRequestId = null;

  for (let attempt = 0; attempt < config.maxAttempts; attempt++) {
    try {
      const response = await makeRequest(
        url,
        { method: config.method, headers: config.headers },
        config.body
      );

      lastRequestId = response.requestId;

      // Check for rate limiting
      if (response.statusCode === 429) {
        const retryAfterHeader = response.headers['retry-after'];
        const retryAfterMs = parseRetryAfter(retryAfterHeader);

        let delayMs;
        if (retryAfterMs !== null) {
          // Use Retry-After header value
          delayMs = retryAfterMs;
          logWarning(
            `Rate limited (429). Retry-After header suggests waiting ${delayMs}ms. Attempt ${attempt + 1}/${config.maxAttempts}.`,
            lastRequestId
          );
        } else {
          // Use exponential backoff
          delayMs = calculateBackoff(attempt, config.baseDelayMs, config.maxDelayMs, config.jitterFactor);
          logWarning(
            `Rate limited (429). No Retry-After header. Using exponential backoff: waiting ${delayMs}ms. Attempt ${attempt + 1}/${config.maxAttempts}.`,
            lastRequestId
          );
        }

        // Only retry if we haven't exhausted attempts
        if (attempt < config.maxAttempts - 1) {
          await sleep(delayMs);
          continue;
        } else {
          // Create an error for the 429 response
          lastError = new Error(`Rate limit exceeded after ${config.maxAttempts} attempts`);
          lastError.statusCode = 429;
          lastError.response = response;
          break;
        }
      }

      // For other 5xx errors, we might also retry
      if (response.statusCode >= 500 && response.statusCode < 600) {
        const delayMs = calculateBackoff(attempt, config.baseDelayMs, config.maxDelayMs, config.jitterFactor);
        logWarning(
          `Server error (${response.statusCode}). Waiting ${delayMs}ms before retry. Attempt ${attempt + 1}/${config.maxAttempts}.`,
          lastRequestId
        );

        if (attempt < config.maxAttempts - 1) {
          await sleep(delayMs);
          continue;
        } else {
          lastError = new Error(`Server error ${response.statusCode} after ${config.maxAttempts} attempts`);
          lastError.statusCode = response.statusCode;
          lastError.response = response;
          break;
        }
      }

      // Success or non-retryable error - return the response
      return response;

    } catch (error) {
      // Network or other errors
      lastError = error;
      const delayMs = calculateBackoff(attempt, config.baseDelayMs, config.maxDelayMs, config.jitterFactor);
      
      logWarning(
        `Request failed: ${error.message}. Waiting ${delayMs}ms before retry. Attempt ${attempt + 1}/${config.maxAttempts}.`,
        lastRequestId
      );

      if (attempt < config.maxAttempts - 1) {
        await sleep(delayMs);
        continue;
      }
    }
  }

  // All retries exhausted
  logError(
    `All ${config.maxAttempts} retry attempts exhausted. Giving up.`,
    lastError,
    lastRequestId
  );

  if (lastError) {
    throw lastError;
  }

  throw new Error('Request failed after all retry attempts');
}

/**
 * Create a configured HTTP client with retry support
 * 
 * @param {object} defaultOptions - Default options for all requests
 * @returns {object} HTTP client with get, post, put, delete methods
 */
function createHttpClient(defaultOptions = {}) {
  const mergeOptions = (options) => ({
    ...defaultOptions,
    ...options,
    headers: {
      ...(defaultOptions.headers || {}),
      ...(options.headers || {})
    }
  });

  return {
    /**
     * Perform a GET request with retry logic
     * @param {string} url - URL to request
     * @param {object} options - Additional options
     * @returns {Promise<{statusCode: number, headers: object, body: string}>}
     */
    get: (url, options = {}) => 
      httpRequestWithRetry(url, mergeOptions({ ...options, method: 'GET' })),

    /**
     * Perform a POST request with retry logic
     * @param {string} url - URL to request
     * @param {string|Buffer|object} body - Request body
     * @param {object} options - Additional options
     * @returns {Promise<{statusCode: number, headers: object, body: string}>}
     */
    post: (url, body, options = {}) => {
      const requestBody = typeof body === 'object' && !(body instanceof Buffer) 
        ? JSON.stringify(body) 
        : body;
      const headers = typeof body === 'object' && !(body instanceof Buffer)
        ? { 'Content-Type': 'application/json', ...(options.headers || {}) }
        : options.headers || {};
      
      return httpRequestWithRetry(url, mergeOptions({ 
        ...options, 
        method: 'POST', 
        body: requestBody,
        headers
      }));
    },

    /**
     * Perform a PUT request with retry logic
     * @param {string} url - URL to request
     * @param {string|Buffer|object} body - Request body
     * @param {object} options - Additional options
     * @returns {Promise<{statusCode: number, headers: object, body: string}>}
     */
    put: (url, body, options = {}) => {
      const requestBody = typeof body === 'object' && !(body instanceof Buffer) 
        ? JSON.stringify(body) 
        : body;
      const headers = typeof body === 'object' && !(body instanceof Buffer)
        ? { 'Content-Type': 'application/json', ...(options.headers || {}) }
        : options.headers || {};
      
      return httpRequestWithRetry(url, mergeOptions({ 
        ...options, 
        method: 'PUT', 
        body: requestBody,
        headers
      }));
    },

    /**
     * Perform a DELETE request with retry logic
     * @param {string} url - URL to request
     * @param {object} options - Additional options
     * @returns {Promise<{statusCode: number, headers: object, body: string}>}
     */
    delete: (url, options = {}) => 
      httpRequestWithRetry(url, mergeOptions({ ...options, method: 'DELETE' })),

    /**
     * Perform a generic HTTP request with retry logic
     * @param {string} url - URL to request
     * @param {object} options - Request options
     * @returns {Promise<{statusCode: number, headers: object, body: string}>}
     */
    request: (url, options = {}) => 
      httpRequestWithRetry(url, mergeOptions(options))
  };
}

module.exports = {
  httpRequestWithRetry,
  createHttpClient,
  calculateBackoff,
  parseRetryAfter,
  DEFAULT_CONFIG
};
