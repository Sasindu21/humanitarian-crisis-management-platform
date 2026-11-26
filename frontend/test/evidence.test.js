import assert from 'node:assert/strict'
import { test } from 'node:test'
import { evidenceProblem, MAX_EVIDENCE_BYTES } from '../src/evidence.js'

test('evidence uploads are checked for type and size before sending', () => {
  assert.equal(evidenceProblem(undefined), 'Choose a file to upload.')
  assert.equal(evidenceProblem({ type: 'image/png', size: 1024 }), '')
  assert.equal(evidenceProblem({ type: 'application/pdf', size: MAX_EVIDENCE_BYTES }), '')
  assert.match(evidenceProblem({ type: 'image/svg+xml', size: 10 }), /Only JPEG, PNG or WebP/)
  assert.match(evidenceProblem({ type: 'text/html', size: 10 }), /Only JPEG, PNG or WebP/)
  assert.equal(evidenceProblem({ type: 'image/jpeg', size: MAX_EVIDENCE_BYTES + 1 }), 'The file is larger than 5 MB.')
})
