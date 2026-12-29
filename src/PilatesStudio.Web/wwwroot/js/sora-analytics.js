import { initializeApp } from "https://www.gstatic.com/firebasejs/13.4.0/firebase-app.js";
import { getAnalytics } from "https://www.gstatic.com/firebasejs/13.4.0/firebase-analytics.js";

const firebaseConfig = {
    apiKey: "AIzaSyCQ_yAh-SLTQps4_mkHPZcKY5kq9zt_HpM",
    authDomain: "sora-pilates-1d050.firebaseapp.com",
    projectId: "sora-pilates-1d050",
    storageBucket: "sora-pilates-1d050.firebasestorage.app",
    messagingSenderId: "891972133229",
    appId: "1:891972133229:web:46753201a17d43eb087a64",
    measurementId: "G-V7ZTME1B18"
};

const app = initializeApp(firebaseConfig);
getAnalytics(app);

