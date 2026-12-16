# 部署指南

需求库构建出来是纯静态文件（`dist/`），放在哪里都能访问。**只有自己用时不需要部署**，`pnpm dev` 本地看就够了。要让别人看时，从下面两种方式里选一个。

## 先选平台

| | Vercel（推荐） | GitHub Pages |
| --- | --- | --- |
| 费用 | 个人免费（Hobby，仅限个人非商业用途）；团队或公司使用请确认是否需要 Pro | 公开仓库免费；**私有仓库需要付费套餐** |
| 能否只让团队看 | 可以，用 Deployment Protection（不同套餐范围不同，开通前请查看当前条款） | 发布出的站点默认**任何人都能访问**，即使仓库是私有的（Enterprise Cloud 除外） |
| PR 预览链接 | 每个 PR 自动生成预览地址，评审很方便 | 没有 |
| 地址 | `https://<项目名>.vercel.app`，可绑定自己的域名 | `https://<用户>.github.io/<仓库>/`，可绑定自己的域名 |
| 配置 | 导入仓库即可，`vercel.json` 已写好 | 打开一个开关、设一个变量，工作流已写好 |

> **国内访问**：`*.vercel.app` 和 `*.github.io` 在中国大陆时常不稳定。绑定自己的域名会好一些，但不保证。如果国内同事必须稳定访问，可以把 `dist/` 放到国内的静态托管或公司内网 Nginx（见文末）。

> **交接提醒**：团队要用的需求库，从一开始就放在组织账号下（GitHub Organization、Vercel Team），不要放个人账号。放在个人账号下，人一离职就要走仓库和项目的转移流程。

## 方式一：Vercel

1. 把需求库推到 GitHub（GitLab.com、Bitbucket 也支持）。
2. 打开 vercel.com → **Add New… → Project** → 选择这个仓库 → **Import**。
3. 框架会自动识别为 Astro，安装和构建命令取自 `vercel.json`，不用改。
   - **嵌入项目**（需求库在 `spec/`）：把 **Root Directory** 设为 `spec`。
4. 点 **Deploy**。完成后得到线上地址。
5. 回到仓库改 `spec.config.yaml` 并提交：
   ```yaml
   site:
     url: https://<你的地址>.vercel.app
   repo:
     commitUrl: https://github.com/<你>/<仓库>/commit/
   ```
   这样 `pnpm spec show` 输出的链接可以直接点开，版本记录里的提交号也能跳到对应提交。

之后每次推送到 `main` 会自动发布，每个 PR 会得到预览地址。

**不用 Git 集成时**可以命令行发布：`npx vercel@latest deploy --prod`（首次会提示登录并关联项目，`.vercel/` 已在 `.gitignore` 中）。

**链接格式**：`vercel.json` 开启了 `cleanUrls`，`/modules/example` 可以直接访问，`/modules/example.html` 会跳转到无扩展名的地址。

## 方式二：GitHub Pages

1. 把需求库推到 GitHub。**嵌入项目**：把 `spec/.github/workflows/pages.yml` 复制到项目根目录的 `.github/workflows/`，并把文件里的 `SPEC_DIR: .` 改成 `SPEC_DIR: spec`。
2. 仓库 **Settings → Pages → Build and deployment → Source** 选 **GitHub Actions**。
3. 仓库 **Settings → Secrets and variables → Actions → Variables** 新建变量 `DEPLOY_PAGES`，值为 `true`。工作流默认不运行，避免没开 Pages 的仓库每次推送都报错。
4. 推送到 `main`，或在 **Actions** 页手动运行 *Deploy to GitHub Pages*。
5. 地址是 `https://<用户>.github.io/<仓库>/`。按 Vercel 第 5 步回填 `site.url`（带上 `/<仓库>`）。

**子路径怎么处理的**：站内链接都写成 `/xxx`。发布到 `/<仓库>/` 子路径时，工作流会在构建和链接检查之后执行 `scripts/rebase.mjs`，把站内地址统一改写为 `/<仓库>/xxx`，补上目录首页，并写入 `.nojekyll`。绑定自定义域名后子路径为空，不会改写。

本地想确认子路径效果：

```bash
pnpm build && pnpm rebase my-spec      # 改写后的 dist/ 不能再跑 pnpm check:links；Git Bash 下不要写前导 /
mkdir -p /tmp/site && rm -rf /tmp/site/my-spec && cp -r dist /tmp/site/my-spec
npx serve /tmp/site                    # 打开 http://localhost:3000/my-spec/
```

## 自己托管（内网 / 国内静态托管）

`pnpm build` 后把 `dist/` 上传即可。站点使用无扩展名地址（`/modules/example` 对应 `modules/example.html`），服务器需要能按 `.html` 回退，Nginx 示例：

```nginx
location / {
  try_files $uri $uri.html $uri/ =404;
}
```

部署在子路径时，先执行 `pnpm rebase <子路径>`（如 `pnpm rebase docs/spec`）。

## 部署前检查

- `pnpm verify` 通过（CI 里的 *Spec verify* 工作流会在每个 PR 自动跑）。
- `spec.config.yaml` 的 `project.name` 已改成自己的项目名。
- 示例模块已删除，或有意保留。
