/** Local checksum validation only; the server repeats these rules. */
export function normalizeLoginName(raw: string): string {
  return raw.trim()
    .replace(/[۰-۹]/g, c => String(c.charCodeAt(0) - 0x06f0))
    .replace(/[٠-٩]/g, c => String(c.charCodeAt(0) - 0x0660))
    .toLowerCase();
}

export function isIranianNationalCode(raw: string): boolean {
  const value = normalizeLoginName(raw);
  if (!/^[0-9]{10}$/.test(value) || /^([0-9])\1{9}$/.test(value)) return false;
  let sum = 0;
  for (let i = 0; i < 9; i++) sum += Number(value[i]) * (10 - i);
  const remainder = sum % 11;
  return Number(value[9]) === (remainder < 2 ? remainder : 11 - remainder);
}

export function isForeignUsername(raw: string): boolean {
  const value = normalizeLoginName(raw);
  return /^[a-z0-9][a-z0-9._-]{2,63}$/.test(value) && /[a-z]/.test(value);
}
