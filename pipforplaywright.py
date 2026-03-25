import os
import re
import subprocess
import sys
 
def accelerate_install():
    # 使用清华源安装核心库
    subprocess.run([
        sys.executable, "-m", "pip", "install", 
        "playwright", 
        "-i", "https://pypi.tuna.tsinghua.edu.cn/simple"
    ], check=True)
    
    # 定位配置文件
    config_path = find_config()
    if not config_path:
        raise FileNotFoundError("找不到Playwright配置文件")
        
    # 替换CDN配置
    with open(config_path, 'r+') as f:
        content = f.read()
        new_content = re.sub(
            r'const PLAYWRIGHT_CDN_MIRRORS = \[.*?\];',
            'const PLAYWRIGHT_CDN_MIRRORS = [\'https://registry.npmmirror.com/-/binary/playwright\'];',
            content
        )
        f.seek(0)
        f.write(new_content)
    
    # 安装浏览器
    subprocess.run([
        sys.executable, "-m", "playwright", "install", "chromium"
    ], check=True)
 
def find_config():
    # 递归查找index.js
    for root, _, files in os.walk(sys.prefix):
        if "index.js" in files:
            path = os.path.join(root, "index.js")
            with open(path) as f:
                if "PLAYWRIGHT_CDN_MIRRORS" in f.read():
                    return path
    return None

if __name__ == "__main__":
    accelerate_install()