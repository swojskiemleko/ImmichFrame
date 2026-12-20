// Helpers for Polish copy shown on the family frame.

/** Genitive form of a Polish first name, used in "od Oli", "od Marka". */
export function genitive(fullName: string | null | undefined): string {
	const name = (fullName ?? '').trim().split(/\s+/)[0] ?? '';
	if (!name) return '';
	const lower = name.toLowerCase();
	const keepCase = (s: string) => s;

	if (lower.endsWith('a')) {
		const stem = name.slice(0, -1);
		const last = stem.slice(-1).toLowerCase();
		if (last === 'j') return keepCase(stem.slice(0, -1) + 'i'); // Maja -> Mai
		if ('kgli'.includes(last)) return keepCase(stem + 'i'); // Kinga -> Kingi, Ola -> Oli, Maria -> Marii
		return keepCase(stem + 'y'); // Ewa -> Ewy
	}
	if (lower.endsWith('ek')) return name.slice(0, -2) + 'ka'; // Marek -> Marka
	if (lower.endsWith('eł')) return name.slice(0, -2) + 'ła'; // Paweł -> Pawła
	if (lower.endsWith('o') || lower.endsWith('e') || lower.endsWith('i') || lower.endsWith('y')) return name;
	return name + 'a'; // Maksym -> Maksyma, Jan -> Jana
}

/** Polish month name in the nominative, e.g. "sierpień". */
const MONTHS = [
	'styczeń',
	'luty',
	'marzec',
	'kwiecień',
	'maj',
	'czerwiec',
	'lipiec',
	'sierpień',
	'wrzesień',
	'październik',
	'listopad',
	'grudzień'
];

export function monthYear(date: Date): string {
	return `${MONTHS[date.getMonth()]} ${date.getFullYear()}`;
}

/** "−2°" with a real minus sign and no decimals. */
export function temperature(value: number | null | undefined): string {
	if (value === null || value === undefined || Number.isNaN(value)) return '';
	const rounded = Math.round(value);
	return `${rounded < 0 ? '−' : ''}${Math.abs(rounded)}°`;
}
