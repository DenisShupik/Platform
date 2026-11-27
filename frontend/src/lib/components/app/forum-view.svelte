<script lang="ts">
	import * as Collapsible from '$lib/components/ui/collapsible'
	import { buttonVariants } from '$lib/components/ui/button'
	import { Separator } from '$lib/components/ui/separator'
	import { CategoryView } from '$lib/components/app'
	import IconChevronUp from '~icons/tabler/chevron-up'
	import {
		type CategoryDto,
		type CategoryId,
		type Count,
		type ForumDto,
		type PostDto,
		type UserDto,
		type UserId
	} from '$lib/utils/client'
	import { formatCountUnit, formatNumber } from '$lib/utils/format'
	import { resolve } from '$app/paths'
	import * as m from '$lib/paraglide/messages'

	let {
		forum,
		categoryCount,
		categories,
		categoryThreadsCount,
		categoryPostsCount,
		categoriesPostsLatest,
		users
	}: {
		forum: ForumDto
		categoryCount?: Count
		categories: CategoryDto[]
		categoryThreadsCount: Map<CategoryId, Count>
		categoryPostsCount: Map<CategoryId, Count>
		categoriesPostsLatest: Map<CategoryId, PostDto>
		users: Map<UserId, UserDto>
	} = $props()

	let isOpen = $state(true)
</script>

<Collapsible.Root
	class="grid w-full rounded-lg border bg-card text-card-foreground shadow-sm"
	bind:open={isOpen}
>
	<div class="flex h-10 items-center bg-muted/40 px-4">
		<a
			href={resolve('/(app)/forums/[forumId=ForumId]', { forumId: forum.forumId })}
			class="text-base font-semibold"
		>
			{forum.title}
		</a>
		<div class="ml-auto flex items-center">
			{#if categoryCount !== undefined}
				<span class="w-28 text-center text-sm font-light whitespace-nowrap">
					{formatNumber(categoryCount)}
					{formatCountUnit(categoryCount, 'category')}
				</span>
				<Collapsible.Trigger
					class={buttonVariants({
						variant: 'ghost',
						class: 'size-8 p-2'
					})}
				>
					<IconChevronUp
						class={`transition-transform duration-200 ${isOpen ? 'rotate-180' : 'rotate-0'}`}
					/>
					<span class="sr-only">{m.common_toggle()}</span>
				</Collapsible.Trigger>
			{/if}
		</div>
	</div>
	{#if categories != null && categories.length !== 0}
		<Collapsible.Content class="px-4 py-2">
			{#each categories ?? [] as category, index (category.categoryId)}
				{@const latestPost = categoriesPostsLatest.get(category.categoryId)}
				<CategoryView
					{category}
					threadCount={categoryThreadsCount.get(category.categoryId)}
					postCount={categoryPostsCount.get(category.categoryId)}
					{latestPost}
					{users}
				/>
				{#if index < (categories?.length ?? 0) - 1}
					<Separator class="my-2" />
				{/if}
			{/each}
		</Collapsible.Content>
	{/if}
</Collapsible.Root>
