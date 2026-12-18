import { kv } from '../../profil'

/** Cihaz kimliği, cihaz sıra numarası ve UUIDv7: sunucuda idempotensi ve sıralama bunlarla kurulur. */
const rastgele = (n: number) => crypto.getRandomValues(new Uint8Array(n))

export function cihazId(): string {
  let id = kv.al('cihaz')
  if (!id) {
    id = 'TEL-' + Array.from(rastgele(2), (b) => b.toString(16).padStart(2, '0')).join('').toUpperCase()
    kv.yaz('cihaz', id)
  }
  return id
}

export function sonrakiSira(): number {
  const n = Number(kv.al('sira') ?? '0') + 1
  kv.yaz('sira', String(n))
  return n
}

/** RFC 9562 UUIDv7: 48 bit milisaniye + rastgele. */
export function uuidv7(ms = Date.now()): string {
  const b = rastgele(16)
  let t = ms
  for (let i = 5; i >= 0; i--) { b[i] = t % 256; t = Math.floor(t / 256) }
  b[6] = (b[6] & 0x0f) | 0x70
  b[8] = (b[8] & 0x3f) | 0x80
  const h = Array.from(b, (x) => x.toString(16).padStart(2, '0')).join('')
  return `${h.slice(0, 8)}-${h.slice(8, 12)}-${h.slice(12, 16)}-${h.slice(16, 20)}-${h.slice(20)}`
}
