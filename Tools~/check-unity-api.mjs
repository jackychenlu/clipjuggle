#!/usr/bin/env node
// Checks the Unity stand-in against Unity's C# reference source, one folder per Unity version.
// Usage: node Tools~/check-unity-api.mjs <folder with one subfolder per version> [stand-in file]
// Each subfolder holds the Runtime/ and Modules/ folders of UnityCsReference at that version's tag.
// Every public line of the stand-in must carry "// ref: <declaration>", and that declaration must appear,
// ignoring spaces, in every version. Exit code 1 if anything is missing.
import { readdirSync, readFileSync, statSync } from 'node:fs'
import { join, dirname } from 'node:path'
import { fileURLToPath } from 'node:url'

const here = dirname(fileURLToPath(import.meta.url))
const [refRoot, standIn = join(here, '..', 'DotNetTests~', 'UnityStandIn', 'UnityStandIn.cs')] = process.argv.slice(2)
if (!refRoot) {
  console.error('usage: node Tools~/check-unity-api.mjs <reference folder> [stand-in file]')
  process.exit(2)
}

const squash = (s) => s.replace(/\s+/g, '')
const lines = readFileSync(standIn, 'utf8').split('\n')
const refs = []
const problems = []
lines.forEach((line, i) => {
  const m = line.match(/\/\/ ref: (.+)$/)
  if (m) refs.push({ line: i + 1, text: m[1].trim() })
  else if (/^\s*public\b/.test(line)) problems.push(`line ${i + 1} is public but has no ref note: ${line.trim()}`)
})

function sources(dir, out = []) {
  for (const name of readdirSync(dir)) {
    const p = join(dir, name)
    if (statSync(p).isDirectory()) sources(p, out)
    else if (name.endsWith('.cs')) out.push(readFileSync(p, 'utf8'))
  }
  return out
}

const versions = readdirSync(refRoot).filter((v) => statSync(join(refRoot, v)).isDirectory()).sort()
if (versions.length === 0) problems.push(`no version folders in ${refRoot}`)
for (const v of versions) {
  const text = squash(sources(join(refRoot, v)).join('\n'))
  const missing = refs.filter((r) => !text.includes(squash(r.text)))
  console.log(`${v}: ${refs.length - missing.length}/${refs.length} declarations found`)
  for (const r of missing) problems.push(`${v}: line ${r.line} not found: ${r.text}`)
}
for (const p of problems) console.log('  ' + p)
process.exit(problems.length ? 1 : 0)
