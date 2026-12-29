'use strict';
const vscode = require('vscode');
const { look } = require('./check');

const SCHEME = 'launch-readiness';
const pages = new Map();
let count = 0;

// Text from the web is shown as text: nothing in it may turn into a link, a picture or a heading.
const plain = (text) => String(text).replace(/\s+/g, ' ').trim().replace(/[\\`*_{}[\]()#+\-!|<>~$&]/g, (c) => '\\' + c).replace(/:\/\//g, ':\u200b//');

function report(r) {
  const of = (level) => r.results.filter((x) => x.level === level);
  const out = [`# ${plain(r.url)}`, ''];
  const mend = of('mend').length;
  out.push(mend ? `**${mend} ${mend === 1 ? 'thing' : 'things'} to mend before a launch.**` : r.read ? '**Nothing to mend.**' : "**That page couldn't be read from here. It says nothing about the page.**", '');
  for (const [level, title] of [['unread', "Couldn't be read"], ['mend', 'To mend'], ['look', 'To look at yourself'], ['ok', 'Fine']]) {
    if (!of(level).length) continue;
    out.push(`## ${title}`, '');
    for (const x of of(level)) out.push(`- **${plain(x.check)}**: ${plain(x.found)}`);
    out.push('');
  }
  return out.join('\n');
}

async function check(context, address) {
  if (typeof address !== 'string') {
    address = await vscode.window.showInputBox({
      title: 'Which home page?', prompt: 'A published page or a local server', value: context.workspaceState.get('address', 'http://localhost:3000'),
    });
  }
  if (!address || !address.trim()) return undefined;
  await context.workspaceState.update('address', address.trim());
  let result;
  try {
    result = await vscode.window.withProgress({ location: vscode.ProgressLocation.Notification, title: 'Looking at ' + address.trim() },
      () => look(address.trim(), vscode.workspace.getConfiguration('launchReadiness').get('links', 25)));
  } catch (error) {
    vscode.window.showErrorMessage(`That page couldn't be read: ${error.message}`);
    return undefined;
  }
  const uri = vscode.Uri.from({ scheme: SCHEME, path: `/${++count}/Launch readiness.md` });
  pages.set(uri.toString(), report(result));
  await vscode.commands.executeCommand('markdown.showPreview', uri);
  return result;
}

function activate(context) {
  context.subscriptions.push(
    vscode.workspace.registerTextDocumentContentProvider(SCHEME, {
      provideTextDocumentContent: (uri) => pages.get(uri.toString()) || 'Check again: this answer is no longer kept.',
    }),
    vscode.workspace.onDidCloseTextDocument((doc) => { if (doc.uri.scheme === SCHEME) pages.delete(doc.uri.toString()); }),
    vscode.commands.registerCommand('launchReadiness.check', (address) => check(context, address)),
  );
  // Editors that know this part of VS Code offer the server to their agent; the others keep the command.
  if (vscode.lm && vscode.lm.registerMcpServerDefinitionProvider && vscode.McpHttpServerDefinition) {
    context.subscriptions.push(vscode.lm.registerMcpServerDefinitionProvider('launchReadiness.launchyay', {
      provideMcpServerDefinitions: () => [new vscode.McpHttpServerDefinition('LaunchYay', vscode.Uri.parse('https://launchyay.com/mcp'))],
    }));
  }
}

module.exports = { activate, deactivate() {}, report };
