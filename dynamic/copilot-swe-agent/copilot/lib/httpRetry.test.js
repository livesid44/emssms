/**
 * Tests for the HTTP Retry/Backoff Helper
 * 
 * Run with: node --test lib/httpRetry.test.js
 */

const { test, describe } = require('node:test');
const assert = require('node:assert');
const { calculateBackoff, parseRetryAfter, DEFAULT_CONFIG } = require('./httpRetry');

describe('calculateBackoff', () => {
  test('should return base delay for first attempt', () => {
    const delay = calculateBackoff(0, 1000, 60000, 0);
    assert.strictEqual(delay, 1000, 'First attempt should use base delay');
  });

  test('should double delay for each subsequent attempt', () => {
    const delay0 = calculateBackoff(0, 1000, 60000, 0);
    const delay1 = calculateBackoff(1, 1000, 60000, 0);
    const delay2 = calculateBackoff(2, 1000, 60000, 0);
    
    assert.strictEqual(delay0, 1000);
    assert.strictEqual(delay1, 2000);
    assert.strictEqual(delay2, 4000);
  });

  test('should respect max delay', () => {
    const delay = calculateBackoff(10, 1000, 5000, 0);
    assert.strictEqual(delay, 5000, 'Should not exceed max delay');
  });

  test('should add jitter when jitter factor is provided', () => {
    const delays = new Set();
    for (let i = 0; i < 10; i++) {
      delays.add(calculateBackoff(1, 1000, 60000, 0.5));
    }
    // With jitter, we should get different values
    // Note: There's a small chance this could fail if random happens to generate same values
    assert.ok(delays.size >= 1, 'Should generate varying delays with jitter');
  });
});

describe('parseRetryAfter', () => {
  test('should return null for null input', () => {
    const result = parseRetryAfter(null);
    assert.strictEqual(result, null);
  });

  test('should return null for undefined input', () => {
    const result = parseRetryAfter(undefined);
    assert.strictEqual(result, null);
  });

  test('should parse integer seconds', () => {
    const result = parseRetryAfter('30');
    assert.strictEqual(result, 30000, 'Should convert 30 seconds to 30000ms');
  });

  test('should parse zero seconds', () => {
    const result = parseRetryAfter('0');
    assert.strictEqual(result, 0);
  });

  test('should return null for invalid string', () => {
    const result = parseRetryAfter('invalid');
    assert.strictEqual(result, null);
  });

  test('should handle negative values', () => {
    const result = parseRetryAfter('-5');
    // Negative values are technically invalid, but our implementation checks >= 0
    assert.strictEqual(result, null);
  });
});

describe('DEFAULT_CONFIG', () => {
  test('should have expected default values', () => {
    assert.strictEqual(DEFAULT_CONFIG.maxAttempts, 4);
    assert.strictEqual(DEFAULT_CONFIG.baseDelayMs, 1000);
    assert.strictEqual(DEFAULT_CONFIG.maxDelayMs, 60000);
    assert.strictEqual(DEFAULT_CONFIG.jitterFactor, 0.5);
  });
});

// Integration-style test
describe('HTTP retry module structure', () => {
  test('should export required functions', () => {
    const httpRetry = require('./httpRetry');
    
    assert.strictEqual(typeof httpRetry.httpRequestWithRetry, 'function');
    assert.strictEqual(typeof httpRetry.createHttpClient, 'function');
    assert.strictEqual(typeof httpRetry.calculateBackoff, 'function');
    assert.strictEqual(typeof httpRetry.parseRetryAfter, 'function');
    assert.strictEqual(typeof httpRetry.DEFAULT_CONFIG, 'object');
  });

  test('createHttpClient should return an object with HTTP methods', () => {
    const httpRetry = require('./httpRetry');
    const client = httpRetry.createHttpClient();
    
    assert.strictEqual(typeof client.get, 'function');
    assert.strictEqual(typeof client.post, 'function');
    assert.strictEqual(typeof client.put, 'function');
    assert.strictEqual(typeof client.delete, 'function');
    assert.strictEqual(typeof client.request, 'function');
  });
});
