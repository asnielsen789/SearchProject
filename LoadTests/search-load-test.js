import http from 'k6/http';
import { check, sleep } from 'k6';
import { Rate, Trend } from 'k6/metrics';

// Custom metrics that map to what we track in Prometheus
const zeroResultRate = new Rate('zero_result_searches');
const dbLatencyProxy = new Trend('response_time_ms');

export const options = {
    scenarios: {
        // Simulates investigators doing steady searches throughout a shift
        steady_load: {
            executor: 'constant-vus',
            vus: 10,
            duration: '1m',
        },
        // Simulates a spike — e.g. an active operation with many users searching
        spike: {
            executor: 'ramping-vus',
            startTime: '1m',
            stages: [
                { duration: '30s', target: 50 },
                { duration: '30s', target: 50 },
                { duration: '30s', target: 0 },
            ],
        },
    },

    // SLA thresholds — tests fail if these are breached
    thresholds: {
        // p99 of all requests must be under 2 seconds
        http_req_duration: ['p(99)<2000'],
        // p95 under 1 second
        'http_req_duration{scenario:steady_load}': ['p(95)<1000'],
        // Error rate under 1%
        http_req_failed: ['rate<0.01'],
        // Zero result rate under 20% — if higher, index may be stale
        zero_result_searches: ['rate<0.20'],
    },
};

// Simulates realistic police record searches
const queries = [
    { terms: ['jensen'],               description: 'single name' },
    { terms: ['toyota', 'corolla'],    description: 'two terms' },
    { terms: ['jensen', 'afd', '2024'], description: 'name with case number' },
    { terms: ['xqznotinindex'],        description: 'unknown term (zero result)' },
];

const BASE_URL = __ENV.BASE_URL || 'http://localhost:30080';

export default function () {
    const query = queries[Math.floor(Math.random() * queries.length)];

    const payload = JSON.stringify({
        query: query.terms,
        maxResults: 10,
        isCaseSensitive: false,
    });

    const res = http.post(`${BASE_URL}/api/search`, payload, {
        headers: { 'Content-Type': 'application/json' },
        tags: { query_type: query.description },
    });

    // Track response time
    dbLatencyProxy.add(res.timings.duration);

    const ok = check(res, {
        'status is 200': (r) => r.status === 200,
        'response has documentHits': (r) => {
            try { return JSON.parse(r.body).documentHits !== undefined; }
            catch (_) { return false; }
        },
    });

    if (ok) {
        const body = JSON.parse(res.body);
        // Track whether this search returned nothing — feeds zero_result_searches metric
        zeroResultRate.add(body.noOfHits === 0);
    }

    sleep(0.5);
}
