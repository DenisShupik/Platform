<script lang="ts">
	import { FieldErrors as FormsnapFieldErrors, type FieldErrorsProps } from 'formsnap'
	import { FieldError } from '$lib/components/ui/field'
	import { cn, type WithoutChildrenOrChild } from '$lib/utils'

	let {
		ref = $bindable(null),
		class: className,
		...restProps
	}: WithoutChildrenOrChild<FieldErrorsProps> = $props()
</script>

<FormsnapFieldErrors bind:ref {...restProps}>
	{#snippet child({ props, errors, errorProps })}
		<!-- Keep the live region mounted before errors are reported. -->
		<FieldError role={undefined} {...props} class={cn(errors.length === 0 && 'sr-only', className)}>
			{#each new Set(errors) as error (error)}
				<div {...errorProps}>{error}</div>
			{/each}
		</FieldError>
	{/snippet}
</FormsnapFieldErrors>
