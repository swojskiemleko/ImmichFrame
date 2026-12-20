<script lang="ts">
	// Frame side of the phone remote: reports what is on screen and runs queued commands.
	import * as api from '$lib/index';
	import { onMount } from 'svelte';
	import { clientIdentifierStore } from '$lib/stores/persist.store';

	interface Props {
		assetId: string | undefined;
		paused: boolean;
		next: () => void;
		back: () => void;
		pause: () => void;
	}

	let { assetId, paused, next, back, pause }: Props = $props();

	const POLL_MS = 3000;
	// The Android app listens on this port for screen and brightness commands.
	const DEVICE_RPC = 'http://127.0.0.1:53287';
	let screenOff = false;

	type Command = { action: string; value?: number | null };

	function device(path: string) {
		fetch(`${DEVICE_RPC}${path}`, { mode: 'no-cors' }).catch(() => {
			// not running inside the Android app: nothing to do
		});
	}

	function run(cmd: Command) {
		switch (cmd.action) {
			case 'next':
				next();
				break;
			case 'previous':
				back();
				break;
			case 'pause':
				if (!paused) pause();
				break;
			case 'play':
				if (paused) pause();
				break;
			case 'off':
				screenOff = true;
				device('/off');
				break;
			case 'on':
				screenOff = false;
				device('/on');
				break;
			case 'brightness':
				if (typeof cmd.value === 'number') device(`/brightness?value=${cmd.value.toFixed(2)}`);
				break;
		}
	}

	async function tick() {
		const id = $clientIdentifierStore;
		if (!id) return;
		try {
			const res = await fetch(`/api/Remote/Report?clientIdentifier=${encodeURIComponent(id)}`, {
				method: 'POST',
				headers: {
					'Content-Type': 'application/json',
					...((api.defaults.headers as Record<string, string>) ?? {})
				},
				body: JSON.stringify({ assetId: assetId ?? null, paused, screenOff })
			});
			if (!res.ok) return;
			const commands: Command[] = await res.json();
			commands.forEach(run);
		} catch {
			// offline: try again next tick
		}
	}

	onMount(() => {
		tick();
		const timer = setInterval(tick, POLL_MS);
		return () => clearInterval(timer);
	});
</script>
