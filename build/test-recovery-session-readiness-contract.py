#!/usr/bin/env python3
"""Negative-path guard: the real recovery founder session is NEVER skipped.

The UI test-only read is given its own bounded timeout under concurrent
GitHub-hosted Windows load, without changing production Bridge defaults,
credentials, authorization, R01 SQLCipher or backup/restore assertions.
"""
from pathlib import Path
import subprocess
ROOT=Path(__file__).resolve().parents[1]
SRC=ROOT/"src/AlTamam.DesktopHost/Bridge/Phase04RecoveryUiSelfCheck.cs"
SCRIPT=ROOT/"build/test-webview-ui-e2e.ps1"
WORKFLOW=ROOT/".github/workflows/windows-release.yml"


def check(source: str, driver: str, workflow: str) -> list[str]:
    bad=[]
    if source.count('api.invoke("GetCurrentSession",{}, {timeoutMs: 45000})')!=1:
        bad.append("Test-only founder session verification requires explicit bounded 45s bridge timeout")
    setup='api.invoke("SetOutputDirectory",{directory:__OUTPUT__}, {timeoutMs: 45000})'
    if source.count(setup)!=1 or source.count('api.invoke("SetOutputDirectory"')!=1:
        bad.append("Test-only output setup requires exactly one bounded 45s request without retry")
    required=(
        'setStage("founder-session-check");',
        'authenticated.data?.username!=="phase04-owner"',
        '!authenticated.data?.sessionNonce',
        'throw Error("real founder session not active before settings navigation")',
        'setStage("configure-recovery-output");',
        'api.invoke("SetOutputDirectory"',
        'PASS R01 real backup restore-preview reset UI and independent encrypted rescue',
    )
    if not all(x in source for x in required):
        bad.append("Real founder authentication, session identity, backup or restore verification removed")
    start='setStage("founder-session-check");'
    request='api.invoke("GetCurrentSession",{}, {timeoutMs: 45000})'
    if start in source and request in source and source.index(start)>source.index(request):
        bad.append("Session verification must run after authenticated login")
    verified='setStage("founder-session-verified-"+Math.round(performance.now()-sessionStarted)+"ms");'
    configure='setStage("configure-recovery-output");'
    navigate='setStage("settings-navigation");'
    positions=[source.find(token) for token in (verified,configure,setup,navigate)]
    if min(positions)<0 or positions!=sorted(positions):
        bad.append("Output setup must follow real session verification and precede settings navigation")
    if 'TimeSpan.FromSeconds(180)' not in source or '$process.WaitForExit(240000)' not in driver:
        bad.append("Native recovery and enclosing process must remain bounded")
    read_budget=(
        'function installRecoverySettingsReadBudget(api,trace)',
        'const reads=new Set(["GetSettingsOverview","GetApplicationVersion",',
        '"GetAutoAttendancePolicy","GetActiveAttendanceStatuses"]);',
        'if(!reads.has(action))return original.call(this,action,payload,options);',
        'options?.timeoutMs===undefined',
        '{...options,timeoutMs:45000}:options;',
        'return original.call(this,action,payload,budget).then(',
        'error=>{record(error?.errorCode||"failed");throw error;}',
        'if(trace.length>8)trace.shift();',
        'settingsReadTrace.join("|")',
        'restoreBridgeInvoke=installRecoverySettingsReadBudget(api,settingsReadTrace);',
        'restoreBridgeInvoke();',
    )
    if not all(token in source for token in read_budget):
        bad.append("Recovery settings read allowance, error propagation or bounded diagnostics removed")
    if all(token in source for token in (read_budget[-2],start)) and source.index(read_budget[-2]) > source.index(start):
        bad.append("Read budget must be installed before recovery authentication")
    if "Phase13Diagnostics" not in driver or 'throw "UI-E2E FAIL:' not in driver:
        bad.append("Failing E2E runs must retain independent non-success diagnostics")
    if "name: phase13-real-windows-e2e-release" not in workflow or "if-no-files-found: error" not in workflow:
        bad.append("Successful evidence must be mandatory and fail closed")
    if "name: phase13-failed-webview-diagnostics" not in workflow or "if: failure()" not in workflow:
        bad.append("Separate failure diagnostics upload must not be misrepresented as successful evidence")
    return bad


def test_mutations(src: str, driver: str, workflow: str):
    assert not check(src,driver,workflow)
    cases=[
        (src.replace('{timeoutMs: 45000}','{}',1),driver,workflow),
        (src.replace('authenticated.data?.username!=="phase04-owner"','false',1),driver,workflow),
        (src.replace('!authenticated.data?.sessionNonce','false',1),driver,workflow),
        (src.replace('setStage("configure-recovery-output");','',1),driver,workflow),
        (src.replace('api.invoke("SetOutputDirectory",{directory:__OUTPUT__}, {timeoutMs: 45000})','api.invoke("SetOutputDirectory",{directory:__OUTPUT__})',1),driver,workflow),
        (src.replace('await api.invoke("SetOutputDirectory",{directory:__OUTPUT__}, {timeoutMs: 45000});','await api.invoke("SetOutputDirectory",{directory:__OUTPUT__}, {timeoutMs: 45000}); await api.invoke("SetOutputDirectory",{directory:__OUTPUT__}, {timeoutMs: 45000});',1),driver,workflow),
        (src.replace('if(!reads.has(action))return original.call(this,action,payload,options);','',1),driver,workflow),
        (src.replace('{...options,timeoutMs:45000}:options;','{...options,timeoutMs:180000}:options;',1),driver,workflow),
        (src.replace('error=>{record(error?.errorCode||"failed");throw error;}','error=>null',1),driver,workflow),
        (src.replace('restoreBridgeInvoke();','',1),driver,workflow),
        (src.replace('TimeSpan.FromSeconds(180)','TimeSpan.FromSeconds(900)',1),driver,workflow),
        (src,driver.replace('Phase13Diagnostics','NoFailureTrace',1),workflow),
        (src,driver,workflow.replace('name: phase13-failed-webview-diagnostics','name: unexpected',1))
    ]
    for a,b,c in cases:
        assert check(a,b,c),"Negative-path mutation silently bypassed required assertion"

def test_read_budget_behavior(source: str):
    # Execute the actual helper injected by C#, not an independent rewrite.
    helper = "function installRecoverySettingsReadBudget(api,trace)" + source.split(
        "function installRecoverySettingsReadBudget(api,trace)",1
    )[1].split("// Test-only, one-way browser",1)[0]
    node = r"""
const assert=require("node:assert/strict");
const calls=[],trace=[];
const rejected=Object.assign(new Error("synthetic failure"),{errorCode:"BridgeTimeout"});
let fail=false;
const original=function(action,payload,options){
  assert.equal(this,api);
  calls.push({action,payload,options});
  return fail?Promise.reject(rejected):Promise.resolve({data:42});
};
const api={invoke:original};
(async()=>{
  const restore=installRecoverySettingsReadBudget(api,trace);
  const payload={};
  for(const action of ["GetSettingsOverview","GetApplicationVersion","GetAutoAttendancePolicy","GetActiveAttendanceStatuses"]){
    assert.equal((await api.invoke(action,payload)).data,42);
    assert.equal(calls.at(-1).options.timeoutMs,45000);
    assert.equal(calls.at(-1).payload,payload);
  }
  const options={timeoutMs:180000};
  await api.invoke("GetSettingsOverview",payload,options);
  assert.equal(calls.at(-1).options,options);
  for(const action of ["SetOutputDirectory","CreateVerifiedBackup","PreviewRestore","CommitFullReset","Login","Logout","GetCurrentSession"]){
    await api.invoke(action,payload,options);
    assert.equal(calls.at(-1).options,options);
  }
  await api.invoke("CommitFullReset",payload);
  assert.equal(calls.at(-1).options,undefined);
  assert.equal(trace.length,5);
  fail=true;
  await assert.rejects(api.invoke("GetSettingsOverview",payload),error=>error===rejected);
  assert.match(trace.at(-1),/^GetSettingsOverview:BridgeTimeout:[0-9]+ms$/);
  fail=false;
  for(let i=0;i<10;i++)await api.invoke("GetSettingsOverview",{});
  assert.equal(trace.length,8);
  restore();
  assert.equal(api.invoke,original);
  console.log("RECOVERY READ BUDGET BEHAVIOR PASS");
})().catch(error=>{console.error(error);process.exitCode=1;});
"""
    result=subprocess.run(["node","-"], input=(helper+"\n"+node).encode("utf-8"),
                          capture_output=True, timeout=30, check=False)
    assert result.returncode==0,result.stderr.decode("utf-8",errors="replace")
    assert b"RECOVERY READ BUDGET BEHAVIOR PASS" in result.stdout


if __name__=="__main__":
    a=SRC.read_text(encoding="utf-8")
    b=SCRIPT.read_text(encoding="utf-8")
    c=WORKFLOW.read_text(encoding="utf-8")
    problems=check(a,b,c)
    if problems: raise SystemExit("RECOVERY SESSION READINESS FAIL:\n"+"\n".join(problems))
    test_mutations(a,b,c)
    test_read_budget_behavior(a)
    print("RECOVERY SESSION READINESS PASS: verified founder nonce + identity, bounded UI-only 45s session/read and single output setup, mandatory failure evidence")
