const vscode = require('vscode');
const assert = require('node:assert/strict');
const { execFileSync } = require('node:child_process');
const wait = (ms) => new Promise((done) => setTimeout(done, ms));
const picture = (name) => { if (process.env.SHOTS) try { execFileSync('import', ['-window', 'root', `${process.env.SHOTS}/${name}.png`]); } catch (e) { console.log('no picture', e.message); } };
exports.run = async () => {
  console.log('VS Code', vscode.version);
  await vscode.extensions.getExtension('launchyay.launch-readiness').activate();
  const r = await vscode.commands.executeCommand('launchReadiness.check', process.env.PAGE);
  assert.ok(r.read);
  assert.ok(r.results.some((x) => x.check === 'title' && x.level === 'mend'));
  await wait(5000);
  picture('check');
  assert.match(vscode.window.tabGroups.activeTabGroup.activeTab.label, /Launch readiness/);
  if (vscode.lm && vscode.lm.registerMcpServerDefinitionProvider) {
    vscode.commands.executeCommand('workbench.mcp.listServer');
    await wait(5000);
    picture('servers');
    await vscode.commands.executeCommand('workbench.action.closeQuickOpen');
  }
};
