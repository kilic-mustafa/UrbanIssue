// Run with node --test UrbanIssue.Tests/nearby.test.cjs
const test = require("node:test");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const vm = require("node:vm");
const source = fs.readFileSync(require("node:path").join(__dirname, "../UrbanIssue.Web/wwwroot/js/nearby.js"), "utf8");

function browser() {
    const nodes = {
        nearScript: { dataset: { denied: "denied", weak: "weak", owner: "user", off: "off", error:"error" } },
        nearToggle: { setAttribute() {}, addEventListener(_, f) { this.click = f; } },
        nearStatus: {},
        nearList: { replaceChildren() { this.rows = []; }, append(a) { this.rows.push(a); } }
    };
    const saved = new Map();
    const alerts = [];
    const events = {};
    const app = {
        document: {
            getElementById: id => nodes[id], addEventListener(n,f) { events[n]=f; },
            createElement: () => ({ children: [], setAttribute() {}, append(...nodes) { this.children.push(...nodes); } })
        },
        navigator: { geolocation: { getCurrentPosition(ok, fail) { app.ok = ok; app.fail = fail; } } },
        sessionStorage: { getItem: k => saved.get(k), setItem: (k,v) => saved.set(k,v), removeItem: k => saved.delete(k) },
        window: { isSecureContext: true, UrbanIssue: { csrfToken: () => "token", toast: msg => alerts.push(msg) } },
        AbortController, setTimeout(fn,ms) { assert.equal(ms,60000); app.next = fn; }, clearTimeout() {},
        fetch: async (_, options) => {
            assert.equal(options.method,"POST");
            assert.equal(options.headers.RequestVerificationToken,"token");
            app.sent = JSON.parse(options.body);
            return { ok: true, json: async () => [{ id:7, title:"Roads", district:"Laleli", meters:80 }] };
        }
    };
    vm.runInNewContext(source, app);
    return { app, nodes, saved, alerts, events };
}

test("no automatic location request, denial and inaccurate readings send nothing", async () => {
    const { app, nodes } = browser();
    assert.equal(app.ok, undefined);
    nodes.nearToggle.click();
    app.fail({ code:1 });
    assert.equal(nodes.nearStatus.textContent,"denied");
    nodes.nearToggle.click();
    await app.ok({coords:{accuracy:800}});
    assert.equal(nodes.nearStatus.textContent,"weak");
    assert.equal(app.sent,undefined);
});

test("one alert per new report, no location storage, no stale callback after disabling", async () => {
    const { app, nodes, saved, alerts, events } = browser();
    nodes.nearToggle.click();
    const coords={latitude:38.61,longitude:27.42,accuracy:10};
    await app.ok({coords});
    assert.deepEqual(app.sent,coords);
    assert.equal(nodes.nearList.rows[0].children[0].href,"/Explore/Details/7");
    assert.equal(saved.get("urban.near.user"),"[7]");
    app.next();
    await app.ok({coords});
    assert.equal(alerts.length,1);
    app.document.hidden=true;
    events.visibilitychange();
    app.document.hidden=false;
    events.visibilitychange();
    nodes.nearToggle.click();
    await app.ok({coords});
    assert.equal(saved.size,0);
    assert.equal(nodes.nearList.rows.length,0);
    assert.equal(alerts.length,1);
});
