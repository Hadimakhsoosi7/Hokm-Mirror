const fs = require('fs');
const path = require('path');
const assert = require('assert');
const {endBrace} = require('./csharp-utils.cjs');
const root = __dirname;
function method(code, name) {
  const re = new RegExp('(?:public|private)\\s+(?:static\\s+)?[\\w.<>]+\\s+' + name + '\\s*\\([^)]*\\)\\s*\\{');
  const m = re.exec(code); assert(m, 'Missing method: ' + name);
  const brace = m.index + m[0].length - 1;
  return {start:m.index, brace, end:endBrace(code, brace)};
}
const paymentBefore = fs.readFileSync(path.join(root, 'Payment.before.cs.txt'), 'utf8');
const boardBefore = fs.readFileSync(path.join(root, 'Leaderboard.before.cs.txt'), 'utf8');
assert(!paymentBefore.includes('RecordMarketPurchase'), 'Payment script already patched; refusing duplicate hooks');
assert(!boardBefore.includes('previous_market_weekly'), 'Leaderboard already patched');
let payment = paymentBefore;
let area = method(payment, 'OnValidPurchase');
let body = payment.slice(area.brace + 1, area.end);
const awards = {};
for (let n = 1; n <= 6; n++) {
  const re = new RegExp('(case\\s+"gem' + n + '"\\s*:\\s*)(user\\.ClientFlexData\\["Resource"\\]\\["Cash"\\]\\.asInt\\s*\\+=\\s*(\\d+)\\s*;)');
  assert(re.test(body), 'Unknown gem award implementation: gem' + n);
  body = body.replace(re, (_, label, statement, cash) => {
    awards['gem'+n] = Number(cash);
    return label + statement + '\n                RecordMarketPurchase(user, purchase, ' + cash + ');';
  });
}
payment = payment.slice(0, area.brace+1) + body + payment.slice(area.end);
const helper = `
    private void RecordMarketPurchase(User user, Purchase purchase, int awardedCash)
    {
        try
        {
            var manager = user.GetEntity("BazaarLeadersService", "MarketLeaderboard");
            if (manager != null)
                manager.Invoke("RecordPurchase", new object[] { user, purchase, awardedCash });
        }
        catch (System.Exception error)
        {
            // Leaderboard availability must not turn a delivered purchase into a payment failure.
            Debug.Log("MarketLeaderboard record failed: " + purchase.OrderId + " / " + error.Message);
        }
    }
`;
payment = payment.slice(0, payment.lastIndexOf('}')) + helper + '}\n';
area = method(boardBefore, 'Global');
const dispatch = `
        // Market board has its own score and weekly namespace; existing boards are unchanged.
        string marketType = request["Type"].asString;
        if (marketType == "market_weekly" || marketType == "previous_market_weekly")
        {
            var market = user.GetEntity("BazaarLeadersService", "MarketLeaderboard");
            if (market == null) throw new System.InvalidOperationException("MarketLeaderboardMissing");
            market.Invoke("Global", new object[] { response, user, request });
            return;
        }
`;
const board = boardBefore.slice(0, area.brace+1) + dispatch + boardBefore.slice(area.brace+1);
let market = fs.readFileSync(path.join(root, 'MarketLeaderboard.cs.txt'), 'utf8');
if (market.includes('// META_METHOD')) {
  const meta = method(boardBefore, 'GenerateLeaderboardMetaData');
  market = market.replace('// META_METHOD', boardBefore.slice(meta.start, meta.end+1));
  fs.writeFileSync(path.join(root, 'MarketLeaderboard.cs.txt'), market);
} else {
  const oldMeta = method(market, 'GenerateLeaderboardMetaData');
  const newMeta = method(boardBefore, 'GenerateLeaderboardMetaData');
  market = market.slice(0, oldMeta.start) + boardBefore.slice(newMeta.start, newMeta.end+1) + market.slice(oldMeta.end+1);
  fs.writeFileSync(path.join(root, 'MarketLeaderboard.cs.txt'), market);
}
fs.writeFileSync(path.join(root, 'Payment.updated.cs.txt'), payment);
fs.writeFileSync(path.join(root, 'Leaderboard.updated.cs.txt'), board);
fs.writeFileSync(path.join(root, 'awards.json'), JSON.stringify(awards, null, 2)+'\n');
console.log('Generated payment hooks and board routing. Actual server awards: '+JSON.stringify(awards));
