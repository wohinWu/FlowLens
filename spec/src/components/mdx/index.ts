// MDX 正文可直接使用的组件（无需 import）。新增组件后在这里登记，并在 docs/standards/prd-guide.md 说明用法。
import PageContract from './PageContract.astro';
import LogicSummary from './LogicSummary.astro';
import Prototype from './Prototype.astro';
import Rule from './Rule.astro';
import Ref from './Ref.astro';
import Todo from './Todo.astro';

export const mdxComponents = { PageContract, LogicSummary, Prototype, Rule, Ref, Todo };
