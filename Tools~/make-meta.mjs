#!/usr/bin/env node
// Writes the .meta file Unity needs beside every asset of the package. A package installed from a git URL is
// read-only, so Unity ignores any file that has no .meta. GUIDs come from the path, so running this again
// changes nothing. With --check it only reports missing, stale or orphaned .meta files (exit code 1).
import { createHash } from 'node:crypto'
import { existsSync, readdirSync, readFileSync, statSync, writeFileSync } from 'node:fs'
import { join, relative, dirname } from 'node:path'
import { fileURLToPath } from 'node:url'

const root = join(dirname(fileURLToPath(import.meta.url)), '..')
const check = process.argv.includes('--check')

// Unity skips names that start with a dot and folders whose name ends with ~.
const skipped = (name) => name.startsWith('.') || name.endsWith('~') || name.endsWith('.meta')

const importer = {
  '.cs': 'MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n',
  '.asmdef': 'AssemblyDefinitionImporter:\n  externalObjects: {}\n',
  '.md': 'TextScriptImporter:\n  externalObjects: {}\n',
  '.txt': 'TextScriptImporter:\n  externalObjects: {}\n',
  'package.json': 'PackageManifestImporter:\n  externalObjects: {}\n',
}
const tail = '  userData: \n  assetBundleName: \n  assetBundleVariant: \n'

function metaFor(path, isDir) {
  const rel = relative(root, path).split('\\').join('/')
  const guid = createHash('md5').update('clipjuggle:' + rel).digest('hex')
  let body
  if (isDir) body = 'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n'
  else {
    const name = rel.split('/').pop()
    const ext = name.includes('.') ? name.slice(name.lastIndexOf('.')) : ''
    body = importer[name] ?? importer[ext] ?? 'DefaultImporter:\n  externalObjects: {}\n'
  }
  return `fileFormatVersion: 2\nguid: ${guid}\n${body}${tail}`
}

const problems = []
function walk(dir) {
  for (const name of readdirSync(dir)) {
    const p = join(dir, name)
    if (name.endsWith('.meta')) {
      const target = p.slice(0, -5)
      if (!existsSync(target)) problems.push(`orphaned: ${relative(root, p)}`)
      continue
    }
    if (skipped(name)) continue
    const isDir = statSync(p).isDirectory()
    const want = metaFor(p, isDir)
    const metaPath = p + '.meta'
    const have = existsSync(metaPath) ? readFileSync(metaPath, 'utf8') : null
    if (have !== want) {
      if (check) problems.push(`${have === null ? 'missing' : 'stale'}: ${relative(root, metaPath)}`)
      else writeFileSync(metaPath, want)
    }
    if (isDir) walk(p)
  }
}
walk(root)
for (const p of problems) console.log(p)
if (check) console.log(problems.length ? `${problems.length} problem(s)` : 'every asset has its .meta file')
process.exit(problems.length ? 1 : 0)
